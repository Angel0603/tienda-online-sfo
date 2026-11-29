import re
import random

from state.session_store import obtener_sesion, guardar_sesion
from state.handoff import (
    en_pausa, pausar, reactivar, info_aviso,
    contar_fallo, reiniciar_fallos, puede_responder_fallback,
)
from handlers.carrito_handler import procesar_carrito, procesar_estado, procesar_ubicacion
from handlers.conversacion_handler import procesar_pregunta, hay_intencion
from services.texto import normalizar, es_cancelar
from services.tienda import url_tienda
from services.registro import registrar_no_entendido
from services.evolution_client import enviar_mensaje
from services.backend_client import get_carrito_de_vendedor
from services.vendedores import vendedor_actual, numero_aviso
from services.bloqueos import esta_bloqueado

# Lo que vuelve a un mensaje un carrito de la tienda es el CÓDIGO, no la frase.
# Antes se miraba la frase "quiero hacer un pedido", y eso traía dos problemas:
# un cliente que la escribía por su cuenta recibía "no encontré el código de tu
# pedido" como primera respuesta de la conversación, y además esa frase saltaba
# la pausa del traspaso, despertando al bot mientras el vendedor atendía.
PATRON_CODIGO = r'Código de pedido:\s*\*?([A-Z0-9]{6})\*?'

# Frases con las que alguien anuncia que quiere comprar, sin nombrar producto.
# No son un carrito: son una intención, y merecen una respuesta útil.
FRASES_PEDIDO = (
    "hacer un pedido",
    "hacer mi pedido",
    "hacer una compra",
    "hacer un encargo",
    "quiero ordenar",
    "quiero encargar",
)

MENSAJE_QUIERO_PEDIR = (
    "¡Con gusto! 😊\n\n"
    "Puedes armar tu pedido en la tienda y mandármelo desde ahí:\n"
    f"{url_tienda()}\n\n"
    "O si prefieres, dime qué producto buscas y te paso el precio."
)

PALABRAS_AGRADECIMIENTO = {"gracias", "thanks", "thank", "perfecto", "excelente", "genial",
                           "bien", "ok", "okey", "bueno", "listo", "muchisimas"}
EMOJIS_AGRADECIMIENTO = ("👍", "🙏", "❤")

RESPUESTAS_AGRADECIMIENTO = [
    "¡Con gusto! Si necesitas algo más, aquí estamos. 😊",
    "¡Gracias a ti! Que tengas un excelente día. 🌟",
    "¡Es un placer atenderte! Vuelve pronto. 😊",
    "¡Claro que sí! Para cualquier cosa estamos aquí. 🙌"
]

ARCHIVOS = {"audio": "un audio", "foto": "una foto", "video": "un video", "documento": "un documento"}

MENSAJE_NO_ENTENDI = (
    "Hola, no entendí tu mensaje. 😊\n\n"
    "Puedes:\n"
    f"• Ver nuestro catálogo en la tienda: \n{url_tienda()}\n"
    "• Preguntar por precios de algún producto\n"
    "• Preguntar por horarios o entregas\n\n"
    "Si prefieres, escríbelo con otras palabras. Si no logro ayudarte, "
    "le paso tu mensaje al vendedor."
)

MENSAJE_NO_ENTENDI_2 = (
    "Sigo sin entender tu mensaje. 😅\n\n"
    "Intenta escribirlo con otras palabras. Si no logro entenderte esta vez, "
    "le paso tu mensaje al vendedor para que te responda."
)

MENSAJE_SOLO_TEXTO = (
    "Por ahora solo puedo leer mensajes de texto, no puedo ver fotos ni escuchar audios. "
    "¿Me lo escribes, por favor? 😊"
)

MENSAJE_SOLO_TEXTO_2 = (
    "Sigo sin poder ver ese archivo. 😅 Si me lo escribes te ayudo; "
    "si no, le paso tu mensaje al vendedor para que te responda."
)

# Al llegar a este número de "no entendí" seguidos, el chat pasa al vendedor
FALLOS_PARA_TRASPASO = 3


def es_agradecimiento(mensaje: str) -> bool:
    """Un agradecimiento es un mensaje corto con una palabra de gracias y sin ninguna pregunta."""
    if any(e in mensaje for e in EMOJIS_AGRADECIMIENTO):
        return True
    tokens = normalizar(mensaje).split()
    if not tokens or len(tokens) > 4 or hay_intencion(mensaje):
        return False
    return any(t in PALABRAS_AGRADECIMIENTO for t in tokens) or "de nada" in " ".join(tokens)


def quiere_pedir(mensaje: str) -> bool:
    """True si el mensaje anuncia una compra sin traer código ni nombrar producto."""
    texto = normalizar(mensaje)
    return any(f in texto for f in FRASES_PEDIDO)


async def traspasar(telefono: str, texto: str, push_name: str, motivo: str, pedido: str | None):
    """Pasa el chat al vendedor: el bot se calla unas horas y le manda un resumen."""
    pausar(telefono)
    reiniciar_fallos(telefono)

    await enviar_mensaje(
        telefono,
        "Ya le pasé tu mensaje al vendedor, te responderá por aquí lo antes posible. 🙌\n\n"
        "Si quieres volver a usar el asistente, escribe *menú*."
    )

    # El número depende de la instancia que recibió el mensaje: cada vendedor
    # recibe los avisos de su propio chat. Sin número no se avisa a nadie,
    # que es preferible a avisarle al vendedor equivocado.
    numero = await numero_aviso()
    if not numero:
        print("AVISO: no se pudo resolver el número del vendedor; no se mandó el resumen.")
        return

    lineas = [
        "📩 *Mensaje de un cliente*",
        f"Cliente: {push_name or 'Sin nombre'}",
        f"Número: +{telefono}",
    ]
    if pedido:
        lineas.append(f"Pedido: #{pedido} (le enviaste un aviso)")
    lineas += [
        f"Motivo: {motivo}",
        f"Escribió: \"{texto[:500]}\"",
        "",
        "Respóndele desde el WhatsApp del negocio. El bot se silenció 12 horas para este chat.",
    ]
    await enviar_mensaje(numero, "\n".join(lineas))


async def _no_entendido(telefono: str, texto: str, push_name: str, mensajes: tuple, motivo: str):
    """Los primeros fallos piden reformular; al llegar al umbral pasa el chat al vendedor."""
    aviso = info_aviso(telefono)
    if aviso:
        await traspasar(telefono, texto, push_name, "Respondió a un aviso tuyo", aviso["pedido"])
        return

    registrar_no_entendido(telefono, texto, motivo)
    n = contar_fallo(telefono)
    if n < FALLOS_PARA_TRASPASO:
        await enviar_mensaje(telefono, mensajes[min(n, len(mensajes)) - 1])
        return

    await traspasar(telefono, texto, push_name, motivo, None)


async def _manejar_archivo(telefono: str, push_name: str, multimedia: str, sesion: dict):
    if multimedia == "sticker":
        return  # los stickers no se contestan

    if sesion.get("estado"):
        if puede_responder_fallback(telefono):
            await enviar_mensaje(telefono, MENSAJE_SOLO_TEXTO)
        return

    nombre = ARCHIVOS.get(multimedia, "un archivo")
    await _no_entendido(telefono, f"[{multimedia}]", push_name,
                        (MENSAJE_SOLO_TEXTO, MENSAJE_SOLO_TEXTO_2), f"Envió {nombre}")


async def _iniciar_pedido(telefono: str, mensaje: str, push_name: str, sesion: dict):
    """
    Pedido nuevo desde la tienda. El carrito puede traer productos de varios
    vendedores; aquí solo se atiende la parte de ESTE vendedor y se le dice al
    cliente a quién más tiene que escribirle.
    """
    match = re.search(PATRON_CODIGO, mensaje)
    if not match:
        await enviar_mensaje(
            telefono,
            f"No encontré el código de tu pedido. Por favor intenta de nuevo "
            f"desde la tienda: {url_tienda()}"
        )
        return

    codigo = match.group(1)

    vendedor = await vendedor_actual()
    if not vendedor:
        print("ERROR: no se pudo resolver el vendedor de esta instancia.")
        await enviar_mensaje(
            telefono,
            "Ahorita no puedo tomar tu pedido 😕. Por favor intenta en un momento."
        )
        return

    carrito = await get_carrito_de_vendedor(codigo, vendedor["id"])
    if not carrito:
        await enviar_mensaje(
            telefono,
            f"No encontré tu pedido. Por favor intenta de nuevo desde la tienda: {url_tienda()}"
        )
        return

    if carrito.get("yaUsado"):
        await enviar_mensaje(
            telefono,
            "Ese pedido ya lo habíamos registrado. ✅\n\n"
            f"Si quieres pedir algo más, arma otro carrito en la tienda:\n {url_tienda()}"
        )
        return

    items = carrito.get("items") or []
    if not items:
        otros = carrito.get("otrosVendedores") or []
        texto = "En tu carrito no hay productos míos. 🤔"
        if otros:
            texto += "\n\n" + _texto_otros_vendedores(otros)
        else:
            texto += f"\n\nPuedes armar uno en la tienda:\n {url_tienda()}"
        await enviar_mensaje(telefono, texto)
        return

    sesion["items"] = [
        {"productoId": item["productoId"], "cantidad": item["cantidad"]}
        for item in items
    ]
    sesion["carrito_codigo"] = codigo
    sesion["vendedor_id"] = vendedor["id"]
    sesion["carrito_texto"] = _formatear_carrito(carrito)
    sesion["otros_vendedores"] = carrito.get("otrosVendedores") or []
    guardar_sesion(telefono, sesion)

    await procesar_carrito(telefono, mensaje, push_name, sesion)


async def manejar_mensaje(telefono: str, mensaje: str, push_name: str,
                          ubicacion: dict | None = None, multimedia: str | None = None):
    mensaje = mensaje or ""

    # 0. Números que el vendedor dejó de atender
    #
    # Antes que nada, y sin contestar nada: una respuesta —aunque fuera "no te
    # puedo atender"— le confirma que hay alguien del otro lado y lo invita a
    # volver con otro número. El silencio es lo único que no da información.
    if await esta_bloqueado(telefono):
        return

    # Un pedido de la tienda trae su código. Solo eso cuenta como pedido nuevo,
    # y solo eso justifica saltarse la pausa del traspaso.
    es_pedido = bool(re.search(PATRON_CODIGO, mensaje))

    # 1. Traspaso activo: el bot se calla (salvo pedido nuevo o "menú")
    if en_pausa(telefono) and not es_pedido:
        if normalizar(mensaje) == "menu":
            reactivar(telefono)
            await enviar_mensaje(telefono, "Listo, ya estoy de nuevo por aquí. 😊 ¿En qué te puedo ayudar?")
        return

    sesion = obtener_sesion(telefono)

    # 2. Mensaje de ubicación (pin o tiempo real)
    #
    # Con un pedido en curso se atiende sea cual sea el paso: el cliente manda
    # el punto cuando se le ocurre, no cuando toca. El carrito decide qué hacer
    # con él según dónde vaya la conversación.
    if ubicacion:
        if sesion.get("estado"):
            await procesar_ubicacion(telefono, ubicacion, sesion)
        elif not ubicacion["en_vivo"]:
            await enviar_mensaje(
                telefono,
                "Recibí tu ubicación 📍. Si quieres hacer un pedido, agrégalo desde la tienda "
                f"({url_tienda()}) y te la pediré cuando haga falta."
            )
        # Las actualizaciones en tiempo real fuera del flujo se ignoran sin responder
        return

    # 3. Audios, fotos, videos, documentos, stickers
    if multimedia:
        await _manejar_archivo(telefono, push_name, multimedia, sesion)
        return

    # 4. Pedido nuevo desde la tienda
    if es_pedido:
        reactivar(telefono)
        await _iniciar_pedido(telefono, mensaje, push_name, sesion)
        return

    # 5. Si hay un pedido en curso, continuar el flujo
    if sesion.get("estado"):
        await procesar_estado(telefono, mensaje, sesion)
        return

    texto = mensaje.strip()
    aviso = info_aviso(telefono)

    # 6. Agradecimientos (si hay un aviso reciente, solo los mensajes cortos)
    if es_agradecimiento(texto) and (not aviso or len(texto) <= 25):
        await enviar_mensaje(telefono, random.choice(RESPUESTAS_AGRADECIMIENTO))
        return

    # 6b. "Cancelar" sin ningún pedido en curso
    if es_cancelar(texto) and not aviso:
        await enviar_mensaje(
            telefono,
            f"No tienes ningún pedido en curso. 😊 Si quieres hacer uno, entra a la tienda:\n {url_tienda()}"
        )
        reiniciar_fallos(telefono)
        return

    # 7. Respuesta a un aviso del vendedor: pasa directo al vendedor
    if aviso:
        await traspasar(telefono, texto, push_name, "Respondió a un aviso tuyo", aviso["pedido"])
        return

    # 7b. Anuncia que quiere comprar, pero sin código y sin nombrar producto.
    # Es el primer mensaje más natural que existe: merece una invitación, no un
    # error. Si en cambio nombra un producto ("quiero 2 bocinas"), estas frases
    # no coinciden y sigue al paso 8, que sí busca en el catálogo.
    if quiere_pedir(texto):
        await enviar_mensaje(telefono, MENSAJE_QUIERO_PEDIR)
        reiniciar_fallos(telefono)
        return

    # 8. Pregunta general
    entendido = await procesar_pregunta(telefono, texto, push_name)
    if entendido:
        reiniciar_fallos(telefono)
    else:
        await _no_entendido(telefono, texto, push_name,
                            (MENSAJE_NO_ENTENDI, MENSAJE_NO_ENTENDI_2), "No entendió su mensaje")


def _texto_otros_vendedores(otros: list) -> str:
    """Aviso de que el carrito tiene productos de otros vendedores y dónde pedirlos."""
    if not otros:
        return ""

    lineas = [
        "⚠️ Tu carrito también tiene productos de "
        + ("otro vendedor" if len(otros) == 1 else f"{len(otros)} vendedores más")
        + ". Cada vendedor entrega por su cuenta, así que esos se piden en su chat:",
        ""
    ]
    for o in otros:
        numero = "".join(c for c in str(o.get("whatsappNumero", "")) if c.isdigit())
        cantidad = o.get("cantidadProductos", 0)
        plural = "producto" if cantidad == 1 else "productos"
        enlace = f" → https://wa.me/52{numero}" if numero else ""
        lineas.append(f"• *{o.get('nombre', 'Otro vendedor')}* ({cantidad} {plural}){enlace}")

    lineas.append("")
    lineas.append("Usa el mismo código de pedido en cada chat.")
    return "\n".join(lineas)


def _formatear_carrito(carrito: dict) -> str:
    texto = ""
    for item in carrito.get("items", []):
        texto += f"• {item['cantidad']}x {item['nombre']} — ${item['precio']}\n"
    texto += f"\n*Total: ${carrito.get('total', 0):.2f}*"

    otros = carrito.get("otrosVendedores") or []
    if otros:
        texto += "\n\n" + _texto_otros_vendedores(otros)
    return texto

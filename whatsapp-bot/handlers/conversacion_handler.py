from services.evolution_client import enviar_mensaje
from services.backend_client import get_productos
from services.texto import tokens_de, coincide, buscar_productos
from services.tienda import url_tienda
from services.vendedores import vendedor_actual
from services.perfil import (
    perfil_actual,
    texto_entregas,
    texto_horario,
    texto_pagos,
    texto_ubicacion,
)

# Palabras clave (sin acentos y en minúsculas). Las de 5 letras o más toleran faltas de ortografía.
PALABRAS_PRECIO = ["precio", "costo", "cuanto", "cuesta", "cuestan", "vale", "valen", "mayoreo", "menudeo"]
PALABRAS_HORARIO = ["horario", "horarios", "hora", "abierto", "abierta", "abren", "abre", "cierran", "cierra"]
PALABRAS_ENVIO = ["envio", "envios", "enviar", "envian", "entrega", "entregas", "entregan",
                  "domicilio", "llevan", "llevar"]
# "tienda" se queda fuera a propósito: con la tolerancia a faltas de ortografía
# se confundiría con "tienen", que es una pregunta de catálogo.
PALABRAS_UBICACION = ["donde", "direccion", "ubicacion", "ubicados", "local", "locales",
                      "sucursal", "sucursales", "llegar", "mapa"]
PALABRAS_PAGO = ["pago", "pagar", "efectivo", "transferencia", "tarjeta", "deposito"]
PALABRAS_AGREGAR = ["agrega", "agregar", "anade", "anadir", "comprar", "quiero", "quisiera",
                    "ocupo", "necesito", "llevo"]
PALABRAS_CATALOGO = ["producto", "productos", "catalogo", "disponible", "disponibles", "venden",
                     "manejan", "tienen", "tiene", "tienes",
                     # "busco bocinas" caía en "no entendí" cuando el vendedor
                     # no tenía ese producto, en vez de ofrecer el catálogo
                     "busco", "buscar", "busca", "buscando", "consigo", "venta"]
PALABRAS_SALUDO = ["hola", "buenos", "buenas", "buen", "hi", "hey", "saludos"]

TODAS_LAS_INTENCIONES = (PALABRAS_PRECIO + PALABRAS_HORARIO + PALABRAS_ENVIO
                         + PALABRAS_UBICACION + PALABRAS_PAGO
                         + PALABRAS_AGREGAR + PALABRAS_CATALOGO + PALABRAS_SALUDO)


async def _obtener_productos() -> list:
    """
    Productos del vendedor de ESTE chat. Cada vendedor contesta desde su propio
    número, así que el bot nunca debe cotizar el catálogo de otro.

    Si no se puede resolver el vendedor se devuelve una lista vacía: es preferible
    decir que no hay productos a dar precios que no son de este negocio.
    """
    vendedor = await vendedor_actual()
    if not vendedor:
        print("AVISO: no se pudo resolver el vendedor; no se consultan productos.")
        return []

    crudo = await get_productos(vendedor["id"])
    if isinstance(crudo, dict):
        for clave in ("datos", "items", "productos", "data", "results"):
            if isinstance(crudo.get(clave), list):
                crudo = crudo[clave]
                break
        else:
            crudo = []
    return [p for p in (crudo or []) if isinstance(p, dict)]


def hay_intencion(mensaje: str) -> bool:
    """True si el mensaje trae alguna palabra que el bot sabe atender."""
    return coincide(tokens_de(mensaje), TODAS_LAS_INTENCIONES)


async def procesar_pregunta(telefono: str, mensaje: str, push_name: str = "") -> bool:
    """Responde preguntas generales. Devuelve True si entendió y respondió, False si no entendió."""
    tokens = tokens_de(mensaje)

    # Orden: lo más específico primero ("hola, ¿a qué hora abren?" es una pregunta de horario)
    if coincide(tokens, PALABRAS_PRECIO):
        await _responder_precios(telefono, mensaje)

    elif coincide(tokens, PALABRAS_HORARIO):
        return await _responder_del_perfil(telefono, texto_horario)

    elif coincide(tokens, PALABRAS_ENVIO):
        return await _responder_del_perfil(
            telefono, lambda p: texto_entregas(p, url_tienda())
        )

    elif coincide(tokens, PALABRAS_UBICACION):
        return await _responder_del_perfil(telefono, texto_ubicacion)

    elif coincide(tokens, PALABRAS_PAGO):
        return await _responder_del_perfil(telefono, texto_pagos)

    elif coincide(tokens, PALABRAS_AGREGAR):
        await _manejar_agregar_producto(telefono, mensaje, push_name)

    elif coincide(tokens, PALABRAS_CATALOGO):
        await _responder_precios(telefono, mensaje)  # muestra el producto si lo nombra, si no el catálogo

    elif coincide(tokens, PALABRAS_SALUDO):
        await _saludar(telefono)

    else:
        # Sin palabras conocidas: si nombra un producto ("bocina tws", "tienen bocinas?"), dar su precio
        try:
            productos = await _obtener_productos()
        except Exception:
            return False
        if buscar_productos(mensaje, productos):
            await _responder_precios(telefono, mensaje)
            return True
        return False  # no entendió: lo decide mensaje_handler (aviso, traspaso o freno)

    return True


async def _responder_del_perfil(telefono: str, armar) -> bool:
    """
    Contesta con lo que diga el perfil del vendedor.

    Devuelve False cuando el perfil no tiene ese dato, y entonces el mensaje
    cuenta como no entendido: mensaje_handler le pasa el chat al vendedor. Es a
    propósito que el bot calle en lugar de inventar un horario, porque un cliente
    que llega a una tienda cerrada no vuelve.
    """
    try:
        perfil = await perfil_actual()
    except Exception as e:
        print(f"ERROR leyendo el perfil: {e}")
        return False

    texto = armar(perfil)
    if not texto:
        return False

    await enviar_mensaje(telefono, texto)
    return True


async def _saludar(telefono: str):
    """El saludo lleva el nombre del vendedor de este chat, no uno fijo."""
    vendedor = await vendedor_actual()
    negocio = (vendedor or {}).get("nombre", "") or "nuestra tienda"

    saludo = f"👋 ¡Hola! Bienvenido a {negocio}."

    # Si el vendedor escribió de qué va su negocio, se lo decimos: es la primera
    # impresión y es lo que da confianza a quien compra por WhatsApp.
    try:
        perfil = await perfil_actual()
    except Exception:
        perfil = None

    descripcion = (perfil or {}).get("descripcion") or ""
    if descripcion.strip():
        saludo += f"\n\n{descripcion.strip()}"

    await enviar_mensaje(
        telefono,
        f"{saludo}\n\n"
        "Puedes ver nuestro catálogo completo en:\n"
        f"{url_tienda()}\n\n"
        "¿En qué te puedo ayudar?"
    )


async def _manejar_agregar_producto(telefono: str, mensaje: str, push_name: str):
    """
    El cliente dice que quiere un producto.

    El bot le da el precio y lo manda a la tienda; NO arma el pedido aquí.

    Antes sí lo armaba, y era un problema: un pedido nacido en el chat no tiene
    código de carrito, así que no se puede comparar con lo que el cliente vio en
    la tienda, se asume cantidad 1 aunque haya dicho "martillos" en plural, y no
    hay forma de saber si quería algo más. El carrito de la tienda resuelve las
    tres cosas, y pasar por él cuesta un toque.
    """
    try:
        productos = await _obtener_productos()
        encontrados = buscar_productos(mensaje, productos)

        if not encontrados:
            await enviar_mensaje(
                telefono,
                "No encontré ese producto. 🤔 ¿Me dices el nombre exacto? "
                f"También puedes verlo en la tienda:\n{url_tienda()}"
            )
            return

        grupos = _agrupar(encontrados)

        if len(grupos) == 1:
            # _detalle_grupo ya termina invitando a la tienda
            await enviar_mensaje(telefono, _detalle_grupo(grupos[0]))
            return

        await enviar_mensaje(telefono, _lista_productos(encontrados))
    except Exception as e:
        print(f"ERROR respondiendo por un producto: {e}")
        await enviar_mensaje(
            telefono,
            "No pude consultar ese producto. Inténtalo de nuevo en unos segundos."
        )


MAX_LISTA = 6          # productos que se muestran como máximo en una respuesta
MAX_CATEGORIAS = 8


def _precio(valor) -> str:
    try:
        v = float(valor)
    except (TypeError, ValueError):
        return str(valor)
    return f"${v:,.0f}" if v == int(v) else f"${v:,.2f}"


def _nombre_base(p: dict) -> str:
    """
    "Audífonos TWS — Rojo" → "Audífonos TWS".

    El backend guarda el nombre ya compuesto, así que se le quita la parte de
    la variante usando el resumen que él mismo manda. Se corta por el final y
    no por el guion a secas, porque hay productos que llevan guion en su nombre.
    """
    nombre = (p.get("nombre") or "").strip()
    resumen = (p.get("resumenAtributos") or "").strip()

    if resumen and nombre.endswith(resumen):
        return nombre[: -len(resumen)].rstrip(" —-·").strip() or nombre

    return nombre


def _agrupar(productos: list) -> list:
    """
    Junta las presentaciones del mismo producto.

    Para el cliente, tres audífonos de colores distintos son un producto con
    tres colores, no tres productos. Listarlos por separado en el chat llena la
    pantalla y hace parecer que hay más surtido del que hay.

    Devuelve grupos con el nombre base, las variantes y los valores a mostrar.
    """
    grupos: list[dict] = []
    por_id: dict[str, dict] = {}

    for p in productos:
        grupo_id = p.get("grupoId")

        if not grupo_id:
            grupos.append({"nombre": p.get("nombre", ""), "productos": [p], "variantes": []})
            continue

        grupo = por_id.get(grupo_id)
        if grupo is None:
            grupo = {"nombre": _nombre_base(p), "productos": [], "variantes": []}
            por_id[grupo_id] = grupo
            grupos.append(grupo)

        grupo["productos"].append(p)

        resumen = (p.get("resumenAtributos") or "").strip()
        if resumen and resumen not in grupo["variantes"]:
            grupo["variantes"].append(resumen)

    return grupos


def _rango_precios(grupo: dict) -> str:
    """Un precio, o un rango cuando las presentaciones no cuestan lo mismo."""
    precios = [p.get("precioMenudeo", 0) for p in grupo["productos"]]
    if not precios:
        return ""

    menor, mayor = min(precios), max(precios)
    return _precio(menor) if menor == mayor else f"{_precio(menor)} a {_precio(mayor)}"


def _detalle_grupo(grupo: dict) -> str:
    """El precio de un producto, diciendo en qué presentaciones viene."""
    primero = grupo["productos"][0]

    respuesta = f"💰 *{grupo['nombre']}*\n\n• Precio unitario: {_rango_precios(grupo)}\n"

    if primero.get("precioMayoreo") and primero.get("cantidadMayoreo"):
        respuesta += (f"• Mayoreo ({primero['cantidadMayoreo']}+ piezas): "
                      f"{_precio(primero['precioMayoreo'])} c/u\n")

        # Las piezas se cuentan sumando colores, igual que en la tienda: vale la
        # pena decirlo, porque es lo que hace que al cliente le convenga llevar
        # varios en lugar de uno
        if len(grupo["variantes"]) > 1:
            respuesta += "  (puedes combinar colores para llegar al mayoreo)\n"

    if grupo["variantes"]:
        respuesta += f"\n• Disponible en: {', '.join(grupo['variantes'])}\n"

    # El pedido se arma en la tienda, no en el chat: ahí el cliente elige
    # cantidades, puede agregar más cosas, y el pedido llega con su código
    respuesta += ("\nPara pedirlo, agrégalo a tu carrito en la tienda y mándame "
                  f"el pedido desde ahí:\n{url_tienda()}")
    return respuesta


def _linea_grupo(grupo: dict) -> str:
    linea = f"• {grupo['nombre']} — {_rango_precios(grupo)}"

    if len(grupo["variantes"]) > 1:
        linea += f" ({len(grupo['variantes'])} presentaciones)"

    return linea


def _lista_productos(encontrados: list) -> str:
    grupos = _agrupar(encontrados)

    lineas = [_linea_grupo(g) for g in grupos[:MAX_LISTA]]
    texto = "Encontré estos productos:\n\n" + "\n".join(lineas)

    if len(grupos) > MAX_LISTA:
        texto += f"\n\nY {len(grupos) - MAX_LISTA} más. Mira todos en la tienda:\n {url_tienda()}"

    texto += "\n\n¿De cuál quieres el precio con más detalle (mayoreo, etc.)?"
    return texto


def _resumen_catalogo(productos: list) -> str:
    """Pocos productos: se listan. Muchos: se pregunta qué busca, sin tirar todo el catálogo."""
    grupos = _agrupar(productos)
    total = len(grupos)

    if total == 0:
        return f"Por ahora no tengo productos para mostrarte. Visita nuestra tienda:\n {url_tienda()}"

    if total <= 8:
        lista = "\n".join(_linea_grupo(g) for g in grupos)
        return (f"Tenemos los siguientes productos disponibles:\n\n{lista}\n\n"
                f"¿Por cuál te interesa saber el precio? Catálogo completo:\n {url_tienda()}")

    categorias = []
    for p in productos:
        for c in p.get("categorias") or []:
            nombre = c.get("nombre") if isinstance(c, dict) and c.get("activa", True) else None
            if nombre and nombre not in categorias:
                categorias.append(nombre)

    if categorias:
        cuerpo = "Algunas categorías:\n" + "\n".join(f"• {c}" for c in categorias[:MAX_CATEGORIAS])
    else:
        cuerpo = "Algunos de nuestros productos:\n" + "\n".join(
            g["nombre"] for g in grupos[:5])

    return (f"Tenemos {total} productos disponibles. 😊\n\n{cuerpo}\n\n"
            "Dime qué estás buscando (por ejemplo: *bocina*) y te paso el precio. "
            f"También puedes ver todo el catálogo aquí:\n {url_tienda()}")


async def _responder_precios(telefono: str, mensaje: str):
    try:
        productos = await _obtener_productos()
        encontrados = buscar_productos(mensaje, productos)

        grupos = _agrupar(encontrados)

        # Un solo producto, aunque venga en cinco colores: se da su precio
        if len(grupos) == 1:
            await enviar_mensaje(telefono, _detalle_grupo(grupos[0]))
        elif grupos:
            await enviar_mensaje(telefono, _lista_productos(encontrados))
        else:
            await enviar_mensaje(telefono, _resumen_catalogo(productos))
    except Exception as e:
        print(f"ERROR respondiendo precios: {e}")
        await enviar_mensaje(
            telefono,
            "En este momento no puedo consultar los precios. Por favor intenta más tarde."
        )

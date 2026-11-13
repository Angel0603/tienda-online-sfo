from services.evolution_client import enviar_mensaje
from services.backend_client import crear_pedido, get_opciones_entrega, marcar_carrito_usado
from state.session_store import guardar_sesion, eliminar_sesion
from services.mapas import extraer_coordenadas, quitar_enlaces
from services.texto import (normalizar, limpiar, es_si, es_no, es_cancelar, direccion_valida,
                            numero_de_opcion, parse_fecha, hoy_mx,
                            nombre_con_sentido, referencia_valida, quitar_prefijo_nombre,
                            normalizar_telefono_mx, formato_telefono)
from services.tienda import url_tienda
from services.registro import registrar_no_entendido

PALABRAS_DOMICILIO = ["domicilio", "entrega", "casa", "3", "tres"]
PALABRAS_TIENDA = ["tienda", "local", "recoger", "recogeré", "sucursal", "uno", "dos", "1", "2"]
PREGUNTA_DIRECCION = (
    "¿Cuál es tu dirección de entrega?\n\n"
    "📍 También puedes enviarme tu ubicación: toca el clip 📎 → *Ubicación* → "
    "*Enviar tu ubicación actual*."
)


def nombre_valido(nombre: str) -> bool:
    return nombre_con_sentido(nombre)


def primer_nombre(nombre_completo: str) -> str:
    """Extrae solo el primer nombre"""
    partes = nombre_completo.strip().split()
    return partes[0].capitalize() if partes else nombre_completo


async def procesar_carrito(telefono: str, mensaje: str, push_name: str, sesion: dict):
    """
    Arranca el flujo del pedido. La sesión ya trae los items, el vendedor y el
    texto del carrito, armados por mensaje_handler con lo que respondió el backend.
    """
    nombre = push_name if nombre_valido(push_name) else ""
    if nombre:
        nombre = primer_nombre(nombre)

    sesion["estado"] = "esperando_nombre" if not nombre else "esperando_opcion_entrega"
    sesion["nombre"] = nombre

    guardar_sesion(telefono, sesion)

    if not nombre:
        await enviar_mensaje(
            telefono,
            "👋 ¡Hola! Recibí tu pedido.\n\nPara continuar, ¿me puedes decir tu nombre?\n\n"
            "_Si ya no quieres continuar, escribe *cancelar*._"
        )
    else:
        await _preguntar_opcion_entrega(telefono, sesion)


async def _cancelar_pedido(telefono: str):
    eliminar_sesion(telefono)
    await enviar_mensaje(
        telefono,
        "Entendido, cancelamos el pedido. 👍 Si quieres hacer otro, entra a nuestra tienda:\n"
        f"🛒 {url_tienda()}"
    )


async def procesar_estado(telefono: str, mensaje: str, sesion: dict):
    estado = sesion.get("estado")

    # En cualquier paso el cliente puede cancelar escribiendo "cancelar" (un simple "no" no cancela)
    if es_cancelar(mensaje):
        await _cancelar_pedido(telefono)
        return

    if estado == "esperando_nombre":
        await _manejar_nombre(telefono, mensaje, sesion)
    elif estado == "esperando_opcion_entrega":
        await _manejar_opcion_entrega(telefono, mensaje, sesion)
    elif estado == "esperando_fecha_recogida":
        await _manejar_fecha_recogida(telefono, mensaje, sesion)
    elif estado == "esperando_direccion":
        await _manejar_direccion(telefono, mensaje, sesion)
    elif estado == "esperando_referencia":
        await _manejar_referencia(telefono, mensaje, sesion)
    elif estado == "esperando_numero_alterno":
        await _manejar_numero_alterno(telefono, mensaje, sesion)
    elif estado == "esperando_confirmacion":
        await _manejar_confirmacion(telefono, mensaje, sesion)


async def _preguntar_opcion_entrega(telefono: str, sesion: dict):
    try:
        # Las opciones son las de este vendedor: sus puntos de recogida y su
        # entrega a domicilio, no los de otro.
        opciones = await get_opciones_entrega(sesion.get("vendedor_id"))
        if not opciones:
            sesion["estado"] = "esperando_direccion"
            guardar_sesion(telefono, sesion)
            await enviar_mensaje(telefono, PREGUNTA_DIRECCION)
            return

        sesion["opciones_entrega"] = opciones
        guardar_sesion(telefono, sesion)

        nombre = sesion.get("nombre", "")
        mensaje = f"Gracias {nombre}. ¿Cómo quieres recibir tu pedido?\n\n"
        for i, opcion in enumerate(opciones, 1):
            mensaje += f"*{i}.* {opcion['nombre']}\n"
        mensaje += "\nResponde con el número de tu opción.\n\n_Para cancelar el pedido escribe *cancelar*._"
        await enviar_mensaje(telefono, mensaje)
    except Exception:
        sesion["estado"] = "esperando_direccion"
        guardar_sesion(telefono, sesion)
        await enviar_mensaje(telefono, PREGUNTA_DIRECCION)


async def _manejar_nombre(telefono: str, mensaje: str, sesion: dict):
    nombre = primer_nombre(quitar_prefijo_nombre(mensaje.strip()))

    if not nombre_valido(nombre):
        registrar_no_entendido(telefono, mensaje, "paso:nombre")
        await enviar_mensaje(
            telefono,
            "No entendí tu nombre 🤔. ¿Me lo puedes escribir de nuevo? (Ej: *Juan*)\n\n"
            "_Si ya no quieres continuar, escribe *cancelar*._"
        )
        return

    sesion["nombre"] = nombre
    sesion["estado"] = "esperando_opcion_entrega"
    guardar_sesion(telefono, sesion)
    await _preguntar_opcion_entrega(telefono, sesion)


async def _manejar_opcion_entrega(telefono: str, mensaje: str, sesion: dict):
    opciones = sesion.get("opciones_entrega", [])
    opcion = None

    # 1) Por número: "2", "la dos", "opción 3", "tercera"
    numero = numero_de_opcion(mensaje)
    if numero and 1 <= numero <= len(opciones):
        opcion = opciones[numero - 1]

    # 2) Por palabras: solo si una única opción encaja (si hay varias, se pide elegir por número)
    if not opcion:
        palabras_mensaje = set(normalizar(mensaje).split())
        candidatas = []
        for o in opciones:
            tipo_opcion = o.get('tipo', '').lower()
            palabras = {w for w in limpiar(o['nombre']).split() if len(w) > 2}
            if tipo_opcion == 'domicilio':
                palabras |= {"domicilio", "casa", "lleven", "llevan", "llevar", "envien", "enviar"}
            elif tipo_opcion == 'recogerentienda':
                palabras |= {"tienda", "recoger", "recogerlo", "sucursal"}
            if palabras_mensaje & palabras:
                candidatas.append(o)
        if len(candidatas) == 1:
            opcion = candidatas[0]

    # Si encontró opción proceder directamente sin enviar error
    if opcion:
        sesion["opcion_entrega_id"] = opcion["id"]
        sesion["opcion_entrega_nombre"] = opcion["nombre"]
        sesion["opcion_entrega_tipo"] = opcion["tipo"]
        guardar_sesion(telefono, sesion)

        if opcion["tipo"] == "RecogerEnTienda":
            sesion["estado"] = "esperando_fecha_recogida"
            guardar_sesion(telefono, sesion)
            await enviar_mensaje(
                telefono,
                f"Perfecto, recogerás en *{opcion['nombre']}*.\n\n"
                "🕐 Horario: *8:00 AM - 5:00 PM*\n\n"
                "⚠️ Si no recoges tu pedido el día elegido antes de las 5:00 PM, "
                "será cancelado automáticamente.\n\n"
                "¿Qué día pasarás a recoger? Puedes escribir *hoy*, *mañana*, un día como "
                "*viernes* o una fecha como *15/11*."
            )
        else:
            sesion["estado"] = "esperando_direccion"
            guardar_sesion(telefono, sesion)
            await enviar_mensaje(telefono, PREGUNTA_DIRECCION)
        return

    # Solo si no encontró nada mostrar error
    registrar_no_entendido(telefono, mensaje, "paso:opcion_entrega")
    lista = "\n".join([f"*{i}.* {o['nombre']}" for i, o in enumerate(opciones, 1)])
    await enviar_mensaje(
        telefono,
        f"No entendí tu respuesta. Por favor elige una opción:\n\n{lista}\n\n"
        "Responde con el número de la opción."
    )


async def _manejar_fecha_recogida(telefono: str, mensaje: str, sesion: dict):
    fecha = parse_fecha(mensaje)

    if fecha is None:
        registrar_no_entendido(telefono, mensaje, "paso:fecha_recogida")
        await enviar_mensaje(
            telefono,
            "No pude entender la fecha. 😅\n\n"
            "Puedes escribir *hoy*, *mañana*, un día como *viernes* o una fecha como *15/11*."
        )
        return

    if fecha < hoy_mx():
        await enviar_mensaje(telefono, "Esa fecha ya pasó. ¿Qué día pasarás a recoger tu pedido?")
        return

    sesion["fecha_recogida"] = fecha.isoformat()
    sesion["estado"] = "esperando_numero_alterno"
    guardar_sesion(telefono, sesion)

    await enviar_mensaje(
        telefono,
        f"Perfecto, te esperamos el *{fecha.strftime('%d/%m/%Y')}*.\n\n"
        "¿Tienes un número alterno al que podamos llamarte en caso de no poder contactarte? "
        "Si no tienes, responde *No*."
    )


async def _manejar_direccion(telefono: str, mensaje: str, sesion: dict):
    mensaje = mensaje.strip()
    resultado = await extraer_coordenadas(mensaje)

    # El mensaje trae un enlace: solo se acepta si es de mapas y tiene coordenadas
    if resultado is not None:
        if resultado["estado"] == "ok":
            texto = quitar_enlaces(mensaje)
            if len(texto) < 5:
                texto = ""
            await _aceptar_ubicacion(telefono, sesion, resultado["lat"], resultado["lng"], texto)
        elif resultado["estado"] == "sin_coords":
            await enviar_mensaje(
                telefono,
                "No pude obtener la ubicación de ese enlace 😕.\n\n"
                "Intenta enviarme tu ubicación desde WhatsApp (📎 → *Ubicación* → "
                "*Enviar tu ubicación actual*) o escribe tu dirección."
            )
        else:
            await enviar_mensaje(
                telefono,
                "Ese enlace no parece ser de una app de mapas 🤔.\n\n"
                "Puedes escribir tu dirección, enviarme tu ubicación de WhatsApp "
                "(📎 → *Ubicación*) o compartir un enlace de *Google Maps*, *Apple Maps* o *Waze*."
            )
        return

    # Sin enlaces: dirección escrita
    if not direccion_valida(mensaje):
        registrar_no_entendido(telefono, mensaje, "paso:direccion")
        await enviar_mensaje(
            telefono,
            "Eso no parece una dirección 🤔.\n\n"
            "Escríbela con calle, número y colonia o comunidad "
            "(ej: *Calle Hidalgo 12, Col. Centro*), o envíame tu ubicación (📎 → *Ubicación*).\n\n"
            "_Si ya no quieres continuar, escribe *cancelar*._"
        )
        return

    sesion["direccion"] = mensaje
    sesion["estado"] = "esperando_referencia"
    guardar_sesion(telefono, sesion)

    await enviar_mensaje(
        telefono,
        "¿Puedes darnos alguna referencia de tu domicilio para encontrarte más fácil? "
        "(Ej: *frente a la tienda Oxxo*, *casa azul con portón negro*)"
    )


async def _manejar_referencia(telefono: str, mensaje: str, sesion: dict):
    referencia = mensaje.strip()
    if not referencia_valida(referencia):
        registrar_no_entendido(telefono, mensaje, "paso:referencia")
        await enviar_mensaje(
            telefono,
            "No entendí la referencia 🤔. Escribe algo como *casa azul con portón negro* "
            "o *frente a la tienda*, o responde *No* si no tienes.\n\n"
            "_Si ya no quieres continuar, escribe *cancelar*._"
        )
        return
    sesion["referencia"] = referencia
    sesion["estado"] = "esperando_numero_alterno"
    guardar_sesion(telefono, sesion)

    await enviar_mensaje(
        telefono,
        "¿Tienes un número alterno al que podamos llamarte en caso de no poder contactarte? "
        "Si no tienes, responde *No*."
    )


async def _manejar_numero_alterno(telefono: str, mensaje: str, sesion: dict):
    respuesta = mensaje.strip()

    if es_no(respuesta):
        sesion["numero_alterno"] = None
    else:
        # Acepta varios formatos (con espacios, guiones, +52, 044...) y lo guarda con 10 dígitos
        numero = normalizar_telefono_mx(respuesta)
        if numero is None:
            registrar_no_entendido(telefono, mensaje, "paso:numero_alterno")
            await enviar_mensaje(
                telefono,
                "No pude reconocer ese número 📞. Escríbelo con 10 dígitos "
                "(ej: *771 341 1218*), o responde *No* si no tienes otro.\n\n"
                "_Si ya no quieres continuar, escribe *cancelar*._"
            )
            return
        sesion["numero_alterno"] = numero

    sesion["estado"] = "esperando_confirmacion"
    guardar_sesion(telefono, sesion)
    await _mostrar_resumen(telefono, sesion)


async def _aceptar_ubicacion(telefono: str, sesion: dict, lat: float, lng: float,
                             texto: str = "", en_vivo: bool = False):
    # Se guarda un enlace construido por el bot con las coordenadas,
    # nunca el enlace original que escribió el cliente
    mapa = f"https://www.google.com/maps?q={lat},{lng}"
    sesion["direccion"] = f"{texto} — Mapa: {mapa}" if texto else f"Ubicación compartida — Mapa: {mapa}"
    sesion["estado"] = "esperando_referencia"
    guardar_sesion(telefono, sesion)

    aviso_en_vivo = ""
    if en_vivo:
        aviso_en_vivo = (
            "\n\nVi que la compartiste en tiempo real. Solo usaré ese punto para tu entrega; "
            "si quieres, ya puedes detener el uso compartido desde tu chat."
        )

    await enviar_mensaje(
        telefono,
        f"📍 ¡Recibí tu ubicación!{aviso_en_vivo}\n\n"
        "¿Puedes darnos alguna referencia de tu domicilio para encontrarte más fácil? "
        "(Ej: *casa azul con portón negro*)"
    )


async def procesar_ubicacion(telefono: str, ubicacion: dict, sesion: dict):
    texto = ubicacion.get("direccion") or ubicacion.get("nombre") or ""
    await _aceptar_ubicacion(
        telefono, sesion, ubicacion["lat"], ubicacion["lng"],
        texto, ubicacion.get("en_vivo", False)
    )


async def _mostrar_resumen(telefono: str, sesion: dict):
    carrito_texto = sesion.get("carrito_texto", "")
    nombre = sesion.get("nombre", "")
    opcion_nombre = sesion.get("opcion_entrega_nombre", "")
    tipo = sesion.get("opcion_entrega_tipo", "")
    direccion = sesion.get("direccion", "")
    referencia = sesion.get("referencia", "")
    fecha_recogida = sesion.get("fecha_recogida", "")
    numero_alterno = sesion.get("numero_alterno")

    entrega_info = ""
    if tipo == "RecogerEnTienda":
        entrega_info = (
            f"🏪 *Recoger en:* {opcion_nombre}\n"
            f"📅 *Fecha de recogida:* {fecha_recogida}"
        )
    else:
        entrega_info = f"🚚 *Entrega a domicilio*\n\n📍 *Dirección:* {direccion}\n"
        # Solo mostrar referencia si existe y no es "no"
        if referencia and referencia.lower() not in ["no", "n", "ninguna"]:
            entrega_info += f"\n📌 *Referencia:* {referencia}\n"

    # Solo mostrar número alterno si existe
    alterno_info = f"\n📞 *Número alterno:* {formato_telefono(numero_alterno)}" if numero_alterno else ""

    await enviar_mensaje(
        telefono,
        f"Perfecto *{nombre}*, confirmo tu pedido:\n\n"
        f"{carrito_texto}\n\n"
        f"{entrega_info}{alterno_info}\n\n"
        f"¿Todo correcto? Responde *SI* para confirmar o *NO* para cancelar."
    )


async def _manejar_confirmacion(telefono: str, mensaje: str, sesion: dict):
    if es_no(mensaje):
        await _cancelar_pedido(telefono)
    elif es_si(mensaje):
        await _confirmar_pedido(telefono, sesion)
    else:
        registrar_no_entendido(telefono, mensaje, "paso:confirmacion")
        await enviar_mensaje(telefono, "Por favor responde *SI* para confirmar o *NO* para cancelar.")


def _recordatorio_otros(sesion: dict) -> str:
    """
    Al cerrar, recuerda al cliente a qué otros vendedores les falta escribir.

    No se menciona el código del carrito: el enlace de WhatsApp ya lo lleva dentro
    del mensaje que se abre escrito, así que el cliente no tiene que hacer nada con
    él, y verlo como un dato suelto confunde más de lo que ayuda.
    """
    otros = sesion.get("otros_vendedores") or []
    if not otros:
        return ""

    lineas = ["", "", "⚠️ Tu carrito también tenía productos de "
              + ("otro vendedor" if len(otros) == 1 else "otros vendedores")
              + ". Toca su enlace para cerrar esa parte:"]

    for o in otros:
        numero = "".join(c for c in str(o.get("whatsappNumero", "")) if c.isdigit())
        nombre = o.get("nombre", "Otro vendedor")
        if numero:
            lineas.append(f"• *{nombre}* → https://wa.me/52{numero}")
        else:
            lineas.append(f"• *{nombre}*")

    lineas.append("")
    lineas.append(f"Si prefieres, vuelve a la tienda y pide desde ahí:\n🛒 {url_tienda()}")
    return "\n".join(lineas)


async def _confirmar_pedido(telefono: str, sesion: dict):
    tipo = sesion.get("opcion_entrega_tipo", "Domicilio")
    vendedor_id = sesion.get("vendedor_id")

    if not vendedor_id:
        # No debería pasar: la sesión se arma con el vendedor resuelto por instancia
        print("ERROR: sesión sin vendedor_id al confirmar el pedido.")
        await enviar_mensaje(
            telefono,
            "Hubo un problema al confirmar tu pedido. Por favor intenta de nuevo."
        )
        return

    datos_pedido = {
        "clienteTelefono": telefono,
        "clienteNombre": sesion.get("nombre", ""),
        "direccionEntrega": sesion.get("direccion", "") if tipo == "Domicilio"
                            else sesion.get("opcion_entrega_nombre", ""),
        "vendedorId": vendedor_id,
        "opcionEntregaId": sesion.get("opcion_entrega_id"),
        "fechaRecogida": sesion.get("fecha_recogida"),
        "numeroAlterno": sesion.get("numero_alterno"),
        "items": sesion.get("items", [])
    }

    try:
        pedido = await crear_pedido(datos_pedido)

        # Marcar usado solo la parte de este vendedor: lo de los demás sigue vivo
        codigo = sesion.get("carrito_codigo")
        if codigo:
            await marcar_carrito_usado(codigo, vendedor_id)

        recordatorio = _recordatorio_otros(sesion)
        eliminar_sesion(telefono)

        await enviar_mensaje(
            telefono,
            f"✅ ¡Pedido confirmado! Tu número de pedido es *#{pedido.get('numeroPedido', '')}*\n\n"
            f"Puedes consultar el estado de tu pedido en:\n"
            f"🛒 {url_tienda()}/mi-pedido\n\n"
            f"Necesitarás tu número de pedido y los *últimos 4 dígitos de tu número de WhatsApp*.\n\n"
            f"Te avisamos cuando esté listo. ¡Gracias! 🙌"
            f"{recordatorio}"
        )
    except Exception as e:
        print(f"ERROR creando el pedido: {e}")
        await enviar_mensaje(
            telefono,
            "Hubo un problema al confirmar tu pedido. Por favor intenta de nuevo."
        )

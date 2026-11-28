from services.evolution_client import enviar_mensaje, enviar_ubicacion
from services.backend_client import (crear_pedido, get_opciones_entrega,
                                     marcar_carrito_usado, get_ultima_entrega)
from state.session_store import guardar_sesion, eliminar_sesion
from services.mapas import extraer_coordenadas, quitar_enlaces
from services.texto import (normalizar, limpiar, es_si, es_no, es_cancelar, direccion_valida,
                            numero_de_opcion, parse_fecha, hoy_mx,
                            nombre_con_sentido, referencia_valida, quitar_prefijo_nombre,
                            normalizar_telefono_mx, formato_telefono)
from services.tienda import url_tienda
from services.perfil import (perfil_actual, local_de_opcion, punto_de_local,
                             texto_recogida, dia_abierto, dias_abiertos_desde,
                             fuera_de_radio, radio_entrega_km)
from services.registro import registrar_no_entendido

PALABRAS_DOMICILIO = ["domicilio", "entrega", "casa", "3", "tres"]
PALABRAS_TIENDA = ["tienda", "local", "recoger", "recogeré", "sucursal", "uno", "dos", "1", "2"]
PREGUNTA_DIRECCION = (
    "¿Cuál es tu dirección de entrega?\n\n"
    "📍 También puedes enviarme tu ubicación: toca el clip 📎 → *Ubicación* → "
    "*Enviar tu ubicación actual*."
)

# Las preguntas de cada paso viven aquí porque ahora se hacen desde dos lados:
# al avanzar en el flujo y al retomar el paso después de recibir una ubicación.
PREGUNTA_REFERENCIA = (
    "¿Puedes darnos alguna referencia de tu domicilio para encontrarte más fácil? "
    "(Ej: *frente a la tienda Oxxo*, *casa azul con portón negro*)"
)

PREGUNTA_NUMERO_ALTERNO = (
    "¿Tienes un número alterno al que podamos llamarte en caso de no poder contactarte? "
    "Si no tienes, responde *No*."
)

PREGUNTA_NOMBRE = (
    "Para continuar, ¿me puedes decir tu nombre?\n\n"
    "_Si ya no quieres continuar, escribe *cancelar*._"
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
        "Entendido, cancelamos el pedido. 👍 \nSi quieres hacer otro, entra a nuestra tienda:\n"
        f"{url_tienda()}"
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
    elif estado == "esperando_confirmar_direccion":
        await _manejar_confirmar_direccion(telefono, mensaje, sesion)
    elif estado == "esperando_que_cambiar":
        await _manejar_que_cambiar(telefono, mensaje, sesion)
    elif estado == "esperando_direccion":
        await _manejar_direccion(telefono, mensaje, sesion)
    elif estado == "esperando_referencia":
        await _manejar_referencia(telefono, mensaje, sesion)
    elif estado == "esperando_numero_alterno":
        await _manejar_numero_alterno(telefono, mensaje, sesion)
    elif estado == "esperando_confirmar_alterno":
        await _manejar_confirmar_alterno(telefono, mensaje, sesion)
    elif estado == "esperando_confirmacion":
        await _manejar_confirmacion(telefono, mensaje, sesion)


async def _preguntar_opcion_entrega(telefono: str, sesion: dict):
    try:
        # Las opciones son las de este vendedor: sus puntos de recogida y su
        # entrega a domicilio, no los de otro.
        opciones = await get_opciones_entrega(sesion.get("vendedor_id"))
        if not opciones:
            await _pedir_direccion(telefono, sesion)
            return

        sesion["opciones_entrega"] = opciones
        guardar_sesion(telefono, sesion)

        nombre = sesion.get("nombre", "")
        await enviar_mensaje(
            telefono,
            f"Gracias {nombre}. ¿Cómo quieres recibir tu pedido?\n\n"
            + _texto_opciones(sesion)
        )
    except Exception:
        await _pedir_direccion(telefono, sesion)


def _pie_compartidos(nombres: list) -> str:
    """
    "Ubicación, referencia y teléfono alterno compartidos anteriormente."

    Concuerda en género y número: con dos datos femeninos dice "compartidas",
    y con uno solo, "compartida". Mezclados, masculino plural, como manda el
    español. Es una línea que el cliente lee de reojo; mal escrita delata que
    la armó una máquina.
    """
    palabras = [n for n, _ in nombres]
    todas_f = all(g == "f" for _, g in nombres)

    if len(palabras) == 1:
        lista = palabras[0]
        participio = "compartida" if todas_f else "compartido"
    else:
        lista = ", ".join(palabras[:-1]) + " y " + palabras[-1]
        participio = "compartidas" if todas_f else "compartidos"

    return f"{lista.capitalize()} {participio} anteriormente."


async def _cargar_ultima(telefono: str, sesion: dict) -> dict:
    """
    Lo que este cliente ya le dio a este vendedor: dirección, referencia y
    número alterno. Se consulta una vez por pedido y se guarda en la sesión,
    porque hacen falta en dos pasos distintos del flujo.
    """
    if "ultima" in sesion:
        return sesion["ultima"]

    sesion["ultima"] = await get_ultima_entrega(telefono, sesion.get("vendedor_id")) or {}
    guardar_sesion(telefono, sesion)

    return sesion["ultima"]


async def _preguntar_alterno(telefono: str, sesion: dict):
    """
    El paso del número alterno, que llega desde el domicilio y desde la
    recogida en tienda. Si ya dio uno antes, se le ofrece en vez de pedirlo:
    el número alterno es del cliente, no del pedido, y casi nunca cambia.
    """
    anterior = (await _cargar_ultima(telefono, sesion)).get("numero_alterno")

    if anterior:
        sesion["estado"] = "esperando_confirmar_alterno"
        guardar_sesion(telefono, sesion)

        await enviar_mensaje(
            telefono,
            f"¿Te dejamos el mismo número alterno?\n\n📞 {formato_telefono(anterior)}\n\n"
            "Responde *sí*, mándame otro, o *no* para quitarlo."
        )
        return

    sesion["estado"] = "esperando_numero_alterno"
    guardar_sesion(telefono, sesion)
    await enviar_mensaje(telefono, PREGUNTA_NUMERO_ALTERNO)


async def _manejar_confirmar_alterno(telefono: str, mensaje: str, sesion: dict):
    """Respuesta a "¿el mismo número alterno?": sí lo deja, no lo quita, otra cosa lo cambia."""
    anterior = (sesion.get("ultima") or {}).get("numero_alterno")

    if es_si(mensaje):
        sesion["numero_alterno"] = anterior
    elif _rechaza_anterior(mensaje):
        sesion["numero_alterno"] = None
    else:
        numero = normalizar_telefono_mx(mensaje.strip())
        if numero is None:
            registrar_no_entendido(telefono, mensaje, "paso:confirmar_alterno")
            await enviar_mensaje(
                telefono,
                "No pude reconocer ese número 📞. Responde *sí* para dejar el "
                f"{formato_telefono(anterior)}, mándame otro con 10 dígitos, o *no* para quitarlo."
            )
            return
        sesion["numero_alterno"] = numero

    sesion["estado"] = "esperando_confirmacion"
    guardar_sesion(telefono, sesion)
    await _mostrar_resumen(telefono, sesion)


async def _pedir_direccion(telefono: str, sesion: dict):
    """
    Lleva al paso de la dirección, pero antes intenta no tener que preguntarla.

    Dos atajos, en este orden: la ubicación que el cliente ya mandó en este
    mismo pedido, y la dirección que usó la última vez con este vendedor. En un
    municipio la gente pide siempre al mismo domicilio; hacerle escribirlo cada
    semana es la parte más pesada del pedido.
    """
    if await _usar_pendiente(telefono, sesion):
        return

    anterior = await _cargar_ultima(telefono, sesion)

    # La dirección de la vez pasada solo se ofrece si todavía entra en el área
    # de reparto: el vendedor pudo haber recortado su radio desde entonces, y
    # ofrecerle al cliente un domicilio que ahora se va a rechazar al confirmar
    # sería hacerle perder el pedido dos veces. El número alterno sí se sigue
    # reutilizando, que es de la persona y no del domicilio.
    hay_direccion = bool(anterior.get("direccion")) and await fuera_de_radio(
        anterior.get("lat"), anterior.get("lng")
    ) is None

    if hay_direccion:
        sesion["estado"] = "esperando_confirmar_direccion"
        guardar_sesion(telefono, sesion)

        # Si la vez pasada compartió el punto, se vuelve a mandar la tarjeta:
        # ver el mapa es lo que le deja comprobar que es el domicilio correcto,
        # cosa que una línea de texto no permite.
        sesion["lat"] = anterior.get("lat")
        sesion["lng"] = anterior.get("lng")
        sesion["referencia_anterior"] = anterior.get("referencia") or ""

        es_mapa = await _mandar_tarjeta(telefono, {**sesion,
                                                   "referencia": anterior.get("referencia")})

        lineas = [f"📍 {'Ubicación ya compartida' if es_mapa else anterior['direccion']}"]
        nombres = [("ubicación", "f") if es_mapa else ("dirección", "f")]


        if anterior.get("referencia"):
            lineas.append(f"📌 {anterior['referencia']}")
            nombres.append(("referencia", "f"))

        if anterior.get("numero_alterno"):
            lineas.append(f"📞 {formato_telefono(anterior['numero_alterno'])}")
            nombres.append(("teléfono alterno", "m"))

        # Se ofrece todo junto y no dato por dato: tres preguntas de sí o no
        # cansan más que escribir la dirección, que es lo que se quería evitar.
        pregunta = ("¿Te lo llevamos igual que la vez pasada?"
                    if len(lineas) > 1 else
                    "¿Te lo llevamos a la misma dirección de la vez pasada?")

        await enviar_mensaje(
            telefono,
            f"{pregunta}\n\n" + "\n".join(lineas) + "\n\n"
            f"_{_pie_compartidos(nombres)}_\n\n"
            "Responde *sí* para usarlos, *cambiar* si quieres modificar alguno, "
            "o mándame la dirección nueva (también puedes enviar tu ubicación 📎)."
        )
        return

    sesion["estado"] = "esperando_direccion"
    guardar_sesion(telefono, sesion)
    await enviar_mensaje(telefono, PREGUNTA_DIRECCION)


# Qué se puede cambiar de lo que se trae del pedido anterior. Cambiar la
# dirección arrastra la referencia: "la casa naranja a 20 metros de la tienda"
# describe un lugar, y conservarla en otro domicilio mandaría al repartidor al
# lugar equivocado con una seña que parece correcta.
CAMBIABLES = {
    "ubicacion": "La dirección (y su referencia)",
    "referencia": "Solo la referencia",
    "alterno": "El número alterno",
}


async def _preguntar_que_cambiar(telefono: str, sesion: dict):
    anterior = sesion.get("ultima") or {}

    opciones = ["ubicacion"]
    if anterior.get("referencia"):
        opciones.append("referencia")
    if anterior.get("numero_alterno"):
        opciones.append("alterno")

    # Con un solo dato guardado no hay nada que elegir
    if len(opciones) == 1:
        sesion["estado"] = "esperando_direccion"
        guardar_sesion(telefono, sesion)
        await enviar_mensaje(telefono, PREGUNTA_DIRECCION)
        return

    sesion["cambiables"] = opciones
    sesion["estado"] = "esperando_que_cambiar"
    guardar_sesion(telefono, sesion)

    lista = "\n".join(f"*{i}.* {CAMBIABLES[k]}" for i, k in enumerate(opciones, 1))

    await enviar_mensaje(
        telefono,
        f"¿Qué quieres cambiar?\n\n{lista}\n\nResponde con el número."
    )


async def _manejar_que_cambiar(telefono: str, mensaje: str, sesion: dict):
    opciones = sesion.get("cambiables", [])
    anterior = sesion.get("ultima") or {}

    numero = numero_de_opcion(mensaje)
    elegida = opciones[numero - 1] if numero and 1 <= numero <= len(opciones) else None

    if elegida is None:
        registrar_no_entendido(telefono, mensaje, "paso:que_cambiar")
        lista = "\n".join(f"*{i}.* {CAMBIABLES[k]}" for i, k in enumerate(opciones, 1))
        await enviar_mensaje(
            telefono,
            f"No entendí. ¿Qué quieres cambiar?\n\n{lista}\n\nResponde con el número."
        )
        return

    sesion.pop("cambiables", None)

    # Lo que no se cambia se da por bueno
    if elegida != "ubicacion":
        sesion["direccion"] = anterior.get("direccion", "")
    if elegida not in ("ubicacion", "referencia"):
        sesion["referencia"] = anterior.get("referencia", "")
    if elegida != "alterno":
        sesion["numero_alterno"] = anterior.get("numero_alterno") or None

    if elegida == "ubicacion":
        sesion.pop("lat", None)
        sesion.pop("lng", None)
        sesion["estado"] = "esperando_direccion"
        guardar_sesion(telefono, sesion)
        await enviar_mensaje(telefono, PREGUNTA_DIRECCION)
        return

    if elegida == "referencia":
        sesion["estado"] = "esperando_referencia"
        guardar_sesion(telefono, sesion)
        await enviar_mensaje(telefono, PREGUNTA_REFERENCIA)
        return

    # El alterno: se pregunta directo, no se le vuelve a ofrecer el que ya dijo
    # que quiere cambiar
    sesion["estado"] = "esperando_numero_alterno"
    guardar_sesion(telefono, sesion)
    await enviar_mensaje(telefono, PREGUNTA_NUMERO_ALTERNO)


# Formas de decir que no a lo de la vez pasada. es_no() solo reconoce el "no"
# pelado, y aquí la gente contesta "mejor no", "otra dirección", "no, cambió".
# Sin esto, esas respuestas se tomaban por la dirección nueva y acababan
# guardadas como domicilio: el pedido salía con "Dirección: mejor no".
NEGATIVAS = {"no", "nel", "nop", "nope", "nunca", "ninguna", "ninguno",
             "otra", "otro", "nueva", "nuevo", "distinta", "distinto",
             "diferente", "cambio", "cambió", "cambiar", "cambia"}


def _dice_que_no(mensaje: str) -> bool:
    """
    True si el mensaje es un rechazo y no una dirección.

    Se exige que sea corto: "no" en una frase larga casi siempre es parte de
    una dirección de verdad ("casa sin número, no tiene portón"), y rechazarla
    sería peor que el error que esto evita.
    """
    tokens = normalizar(mensaje).split()

    return 0 < len(tokens) <= 3 and any(t in NEGATIVAS for t in tokens)


def _rechaza_anterior(mensaje: str) -> bool:
    """
    True si el cliente está rechazando el dato de la vez pasada.

    Es más amplio que _dice_que_no porque aquí la pregunta es cerrada —sí,
    cambiar, o el dato nuevo— y la gente contesta con frases: "no en otra
    direccion", "no, mejor otra", "no esa ya no es". Con el límite de tres
    palabras esas respuestas se colaban como si fueran la dirección nueva, y
    el pedido salía con *Dirección: no en otra direccion*.

    La regla es la negación al principio: nadie empieza a dictar su domicilio
    con "no". Lo peor que puede pasar es que alguien escriba "no tiene número,
    casa azul" como dirección y se le pregunte una vez más, que es barato al
    lado de guardar una dirección que no existe.
    """
    tokens = normalizar(mensaje).split()

    return any(t in NEGATIVAS for t in tokens[:3])


async def _manejar_confirmar_direccion(telefono: str, mensaje: str, sesion: dict):
    """
    Respuesta a "¿la misma dirección de la vez pasada?".

    Un *sí* la reutiliza. Cualquier otra cosa se trata como la dirección nueva,
    porque lo natural es contestar con ella directamente en vez de decir "no" y
    esperar a que la vuelvan a pedir.
    """
    anterior = sesion.get("ultima") or {}

    if any(t in ("cambiar", "cambia", "cambiarlo") for t in normalizar(mensaje).split()):
        await _preguntar_que_cambiar(telefono, sesion)
        return

    if es_si(mensaje):
        sesion["direccion"] = anterior.get("direccion", "")
        sesion["lat"] = anterior.get("lat")
        sesion["lng"] = anterior.get("lng")

        # Cada dato que ya se tenía se da por bueno y su pregunta se brinca.
        # Sin referencia se pregunta solo esa; con las dos se va al resumen.
        if not anterior.get("referencia"):
            sesion["estado"] = "esperando_referencia"
            guardar_sesion(telefono, sesion)
            await enviar_mensaje(telefono, f"Perfecto 👍\n\n{PREGUNTA_REFERENCIA}")
            return

        sesion["referencia"] = anterior["referencia"]

        if not anterior.get("numero_alterno"):
            guardar_sesion(telefono, sesion)
            await enviar_mensaje(telefono, "Perfecto 👍")
            await _preguntar_alterno(telefono, sesion)
            return

        sesion["numero_alterno"] = anterior["numero_alterno"]
        sesion["estado"] = "esperando_confirmacion"
        guardar_sesion(telefono, sesion)

        await enviar_mensaje(telefono, "Perfecto 👍")
        await _mostrar_resumen(telefono, sesion)
        return

    # Rechazar lo de la vez pasada descarta el paquete entero: el alterno se
    # vuelve a ofrecer en su paso, que es donde el cliente lo espera.
    sesion.pop("lat", None)
    sesion.pop("lng", None)
    sesion["estado"] = "esperando_direccion"
    guardar_sesion(telefono, sesion)

    if _rechaza_anterior(mensaje):
        await enviar_mensaje(telefono, PREGUNTA_DIRECCION)
        return

    # Lo que no es ni sí ni no se trata como la dirección nueva, que es como
    # responde la mayoría. Si no parece una dirección, ese paso la rechaza y
    # la vuelve a pedir.
    await _manejar_direccion(telefono, mensaje, sesion)


async def _usar_pendiente(telefono: str, sesion: dict) -> bool:
    """
    Si el cliente ya había mandado su ubicación, se usa y el paso de la
    dirección se salta. Volver a pedírsela sería desconocer algo que acaba de
    dar, que es la clase de cosa que hace que la gente abandone el pedido.
    """
    direccion = sesion.pop("ubicacion_pendiente", None)
    if not direccion:
        return False

    sesion["direccion"] = direccion
    sesion["estado"] = "esperando_referencia"
    guardar_sesion(telefono, sesion)

    await enviar_mensaje(
        telefono,
        f"Usaré la ubicación que me mandaste 📍\n\n{PREGUNTA_REFERENCIA}"
    )
    return True


def _texto_opciones(sesion: dict) -> str:
    """La lista numerada de opciones de entrega, con su instrucción."""
    opciones = sesion.get("opciones_entrega", [])
    lineas = [f"*{i}.* {o['nombre']}" for i, o in enumerate(opciones, 1)]

    return ("\n".join(lineas)
            + "\n\nResponde con el número de tu opción."
            + "\n\n_Para cancelar el pedido escribe *cancelar*._")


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
            await _guardar_local(telefono, sesion, opcion)
            guardar_sesion(telefono, sesion)

            local = sesion.get("local") or {}
            punto = (local.get("lat"), local.get("lng"))

            # El mapa primero: el cliente tiene que saber a dónde va antes de
            # comprometerse con un día
            if punto[0] is not None:
                await enviar_ubicacion(
                    telefono, punto[0], punto[1],
                    nombre=opcion["nombre"],
                    direccion=local.get("direccion") or ""
                )

            partes = [f"Perfecto, recogerás en *{opcion['nombre']}*."]
            if local.get("texto"):
                partes.append(local["texto"])

            partes.append(
                "⚠️ Si no pasas por tu pedido el día que elijas, se cancela "
                "automáticamente."
            )
            partes.append(
                "¿Qué día pasarás a recoger? Puedes escribir *hoy*, *mañana*, un día como "
                "*viernes* o una fecha como *15/11*."
            )

            await enviar_mensaje(telefono, "\n\n".join(partes))
        else:
            await _pedir_direccion(telefono, sesion)
        return

    # Solo si no encontró nada mostrar error
    registrar_no_entendido(telefono, mensaje, "paso:opcion_entrega")
    await enviar_mensaje(
        telefono,
        "No entendí tu respuesta. Por favor elige una opción:\n\n"
        + _texto_opciones(sesion)
    )


async def _guardar_local(telefono: str, sesion: dict, opcion: dict):
    """
    Deja en la sesión lo que hay que decirle al cliente sobre el local.

    Se guarda ya resuelto y no solo el id: el resumen lo vuelve a necesitar y
    así no se consulta el perfil dos veces, ni se queda sin dirección si para
    entonces el backend no responde.
    """
    perfil = await perfil_actual()
    local = local_de_opcion(perfil, opcion.get("localId"), opcion.get("nombre", ""))

    if not local:
        sesion["local"] = {}
        return

    punto = punto_de_local(local)

    sesion["local"] = {
        "direccion": local.get("direccion") or "",
        "referencia": local.get("referencia") or "",
        "texto": texto_recogida(local),
        "horarios": local.get("horarios") or [],
        "lat": punto[0] if punto else None,
        "lng": punto[1] if punto else None,
    }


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

    # El bot acaba de decirle el horario del local; aceptar un día cerrado
    # después de eso lo manda a una tienda con la cortina abajo.
    horarios = (sesion.get("local") or {}).get("horarios")

    if dia_abierto(horarios, fecha) is False:
        registrar_no_entendido(telefono, mensaje, "paso:fecha_recogida_cerrado")

        texto = f"Ese día ({fecha.strftime('%d/%m/%Y')}) el local está cerrado. 😕"

        proximos = dias_abiertos_desde(horarios, hoy_mx())
        if proximos:
            texto += "\n\nPuedes pasar:\n" + "\n".join(f"• {p}" for p in proximos)
            texto += "\n\n¿Cuál te queda mejor?"
        else:
            texto += "\n\n¿Qué otro día te gustaría pasar?"

        await enviar_mensaje(telefono, texto)
        return

    sesion["fecha_recogida"] = fecha.isoformat()
    guardar_sesion(telefono, sesion)

    await enviar_mensaje(telefono, f"Perfecto, te esperamos el *{fecha.strftime('%d/%m/%Y')}*.")
    await _preguntar_alterno(telefono, sesion)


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
    # Una dirección escrita no tiene punto: el de antes ya no corresponde
    sesion.pop("lat", None)
    sesion.pop("lng", None)
    sesion["estado"] = "esperando_referencia"
    guardar_sesion(telefono, sesion)

    await enviar_mensaje(telefono, PREGUNTA_REFERENCIA)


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
    # Un "no" es ausencia de referencia, no una referencia que diga "no":
    # guardarlo tal cual se lo ofrecería al cliente en su siguiente pedido
    sesion["referencia"] = "" if _dice_que_no(referencia) else referencia
    guardar_sesion(telefono, sesion)

    await _preguntar_alterno(telefono, sesion)


async def _manejar_numero_alterno(telefono: str, mensaje: str, sesion: dict):
    respuesta = mensaje.strip()

    if _dice_que_no(respuesta):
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


def _direccion_de_mapa(lat: float, lng: float, texto: str = "") -> str:
    """
    El texto de la dirección cuando el cliente mandó un punto.

    Ya no lleva el enlace pegado: las coordenadas van en su propio campo y
    viajan hasta el pedido, así que meterlas también aquí solo servía para
    ensuciar el resumen con una URL de ochenta caracteres que nadie lee.
    """
    return f"{texto} — ubicación compartida" if texto else "Ubicación ya compartida"


async def _mandar_tarjeta(telefono: str, sesion: dict) -> bool:
    """
    Manda el punto como mensaje de tipo ubicación.

    WhatsApp lo dibuja como un mapa centrado en el pin. Va antes del mensaje
    que lo menciona, para que el cliente vea el mapa y debajo la pregunta.
    """
    lat, lng = sesion.get("lat"), sesion.get("lng")
    if lat is None or lng is None:
        return False

    return await enviar_ubicacion(
        telefono, lat, lng,
        nombre="Ubicación de entrega",
        direccion=sesion.get("referencia") or ""
    )


async def _avisar_lejos(telefono: str, sesion: dict, km: float, siguiente: str = ""):
    """
    Le dice al cliente que su ubicación queda fuera del área de reparto, y le
    ofrece recoger en tienda.

    Se avisa en el momento en que llega el punto y no al final del pedido: si
    el límite se revisara al confirmar, el cliente habría escrito su nombre, su
    referencia y su teléfono para que entonces le dijeran que no se puede.
    """
    perfil = await perfil_actual()
    radio = radio_entrega_km(perfil)

    partes = [
        f"😕 Esa ubicación está a unos *{km:.0f} km* de la tienda"
        + (f", y solo entregamos hasta *{radio} km* a la redonda." if radio else ".")
    ]

    # Los puntos de recogida, que son la salida real para un cliente lejano
    opciones = sesion.get("opciones_entrega") or []
    if not opciones:
        try:
            opciones = await get_opciones_entrega(sesion.get("vendedor_id")) or []
            sesion["opciones_entrega"] = opciones
            guardar_sesion(telefono, sesion)
        except Exception:
            opciones = []

    recogidas = [o for o in opciones if o.get("tipo") == "RecogerEnTienda"]

    if recogidas:
        partes.append(
            "Pero puedes pasar a recoger tu pedido:\n"
            + "\n".join(f"• {o['nombre']}" for o in recogidas)
        )

    partes.append(
        "Si tienes otra dirección más cerca, mándamela o envíame su ubicación 📎."
    )

    if siguiente:
        partes.append(siguiente)

    await enviar_mensaje(telefono, "\n\n".join(partes))


async def _aceptar_ubicacion(telefono: str, sesion: dict, lat: float, lng: float,
                             texto: str = "", en_vivo: bool = False):
    # Fuera del área de reparto no se guarda: una dirección a la que no se va a
    # llegar no es mejor que ninguna, y el paso se queda donde está para que el
    # cliente pueda mandar otra.
    km = await fuera_de_radio(lat, lng)
    if km is not None:
        sesion["estado"] = "esperando_direccion"
        sesion.pop("cambiables", None)
        guardar_sesion(telefono, sesion)
        await _avisar_lejos(telefono, sesion, km)
        return

    sesion["direccion"] = _direccion_de_mapa(lat, lng, texto)
    sesion["lat"] = lat
    sesion["lng"] = lng
    sesion["estado"] = "esperando_referencia"
    guardar_sesion(telefono, sesion)

    await enviar_mensaje(
        telefono,
        f"📍 ¡Recibí tu ubicación!{AVISO_EN_VIVO if en_vivo else ''}\n\n{PREGUNTA_REFERENCIA}"
    )


AVISO_EN_VIVO = (
    "\n\nVi que la compartiste en tiempo real. Solo usaré ese punto para tu entrega; "
    "si quieres, ya puedes detener el uso compartido desde tu chat."
)


async def procesar_ubicacion(telefono: str, ubicacion: dict, sesion: dict):
    """
    Una ubicación recibida en CUALQUIER paso del pedido.

    En un municipio sin nombres de calle, el punto en el mapa suele ser la
    dirección de verdad, y el cliente lo manda cuando se le ocurre: a veces
    antes de que se la pidan, a veces después de haberla escrito. Que el bot la
    ignorara por llegar a destiempo lo obligaba a describir con palabras algo
    que ya había mandado bien.
    """
    texto = ubicacion.get("direccion") or ubicacion.get("nombre") or ""
    en_vivo = ubicacion.get("en_vivo", False)
    aviso = AVISO_EN_VIVO if en_vivo else ""

    estado = sesion.get("estado")

    # El paso donde se estaba esperando: se acepta y se sigue de largo
    if estado in ("esperando_direccion", "esperando_confirmar_direccion",
                  "esperando_que_cambiar"):
        sesion.pop("cambiables", None)
        await _aceptar_ubicacion(
            telefono, sesion, ubicacion["lat"], ubicacion["lng"], texto, en_vivo
        )
        return

    direccion = _direccion_de_mapa(ubicacion["lat"], ubicacion["lng"], texto)
    recoge = sesion.get("opcion_entrega_tipo") == "RecogerEnTienda"

    # La pregunta del paso en que estaba, para repetírsela: el cliente mandó la
    # ubicación en medio de otra cosa, y si solo se le contesta por el punto se
    # queda sin saber qué le toca responder.
    if estado == "esperando_nombre":
        siguiente = PREGUNTA_NOMBRE
    elif estado == "esperando_opcion_entrega":
        siguiente = _texto_opciones(sesion)
    elif estado == "esperando_fecha_recogida":
        siguiente = "¿Qué día pasarás a recoger tu pedido?"
    else:
        siguiente = ""

    # El área de reparto se revisa antes de guardar nada. No se revisa cuando
    # el pedido es para recoger en tienda: ahí la distancia del cliente no
    # importa, es él quien va.
    if not recoge:
        km = await fuera_de_radio(ubicacion["lat"], ubicacion["lng"])
        if km is not None:
            await _avisar_lejos(telefono, sesion, km, siguiente)
            return

    sesion["lat"] = ubicacion["lat"]
    sesion["lng"] = ubicacion["lng"]

    # Todavía no se sabe si habrá entrega a domicilio: se guarda aparte y se
    # usa en cuanto el cliente elija. Pisar `direccion` aquí la metería en un
    # pedido de recoger en tienda, donde no significa nada.
    if estado in ("esperando_nombre", "esperando_opcion_entrega", "esperando_fecha_recogida"):
        sesion["ubicacion_pendiente"] = direccion
        guardar_sesion(telefono, sesion)

        guardada = (
            "📍 Guardé tu ubicación."
            if not recoge else
            "📍 Recibí tu ubicación. Como vas a recoger en tienda no hace falta, "
            "pero la dejo guardada por si cambias de opinión."
        )

        await enviar_mensaje(telefono, f"{guardada}{aviso}\n\n{siguiente}")
        return

    # Ya hay dirección y el cliente manda el punto: lo nuevo gana. Mandar la
    # ubicación después de escribir la dirección es la forma de corregirla.
    if recoge:
        sesion["ubicacion_pendiente"] = direccion
        guardar_sesion(telefono, sesion)
        await enviar_mensaje(
            telefono,
            "📍 Recibí tu ubicación, pero tu pedido es para recoger en "
            f"*{sesion.get('opcion_entrega_nombre', 'tienda')}*, así que no la necesito."
        )
        return

    sesion["direccion"] = direccion
    guardar_sesion(telefono, sesion)

    if estado == "esperando_referencia":
        await enviar_mensaje(telefono, f"📍 ¡Recibí tu ubicación!{aviso}\n\n{PREGUNTA_REFERENCIA}")
        return

    if estado in ("esperando_numero_alterno", "esperando_confirmar_alterno"):
        await enviar_mensaje(telefono, f"📍 Listo, usaré esa ubicación para la entrega.{aviso}")
        await _preguntar_alterno(telefono, sesion)
        return

    if estado == "esperando_confirmacion":
        await enviar_mensaje(telefono, f"📍 Cambié la dirección por tu ubicación.{aviso}")
        await _mostrar_resumen(telefono, sesion)
        return


def _fecha_bonita(iso: str) -> str:
    """
    '2026-11-28' → '28-11-2026'.

    En la sesión y en el backend la fecha va en ISO, que es lo correcto para
    guardarla y ordenarla. Pero a un cliente mexicano "2026-11-28" lo obliga a
    descifrar en qué orden vienen el día y el mes, y basta con que lo lea al
    revés para que llegue el día equivocado.
    """
    partes = (iso or "").split("-")

    return f"{partes[2]}-{partes[1]}-{partes[0]}" if len(partes) == 3 else iso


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
        local = sesion.get("local") or {}

        entrega_info = f"🏪 *Recoger en:* {opcion_nombre}"
        if local.get("direccion"):
            entrega_info += f"\n📍 {local['direccion']}"
        if local.get("referencia"):
            entrega_info += f"\n📌 {local['referencia']}"

        entrega_info += f"\n📅 *Fecha de recogida:* {_fecha_bonita(fecha_recogida)}"
    else:
        entrega_info = f"🚚 *Entrega a domicilio*\n\n📍 *Dirección:* {direccion}\n"
        # Solo mostrar referencia si existe y no es "no"
        if referencia:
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
    lineas.append(f"Si prefieres, vuelve a la tienda y pide desde ahí:\n{url_tienda()}")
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

    local = sesion.get("local") or {}
    recoge = tipo == "RecogerEnTienda"

    # El punto del pedido es a dónde hay que ir: la casa del cliente si se
    # entrega, el local si se recoge. Sin esto el panel solo tenía el nombre
    # del local y acababa buscándolo como texto en Maps, que encuentra
    # cualquier cosa con un nombre parecido.
    #
    # La dirección sigue la misma idea: en un pedido de recoger vale más la
    # calle del local que repetir su nombre, que ya va en la opción de entrega.
    datos_pedido = {
        "clienteTelefono": telefono,
        "clienteNombre": sesion.get("nombre", ""),
        "direccionEntrega": (local.get("direccion") or sesion.get("opcion_entrega_nombre", ""))
                            if recoge else sesion.get("direccion", ""),
        "referencia": local.get("referencia") if recoge else sesion.get("referencia"),
        "latitud": local.get("lat") if recoge else sesion.get("lat"),
        "longitud": local.get("lng") if recoge else sesion.get("lng"),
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

        # El punto se lee antes de borrar la sesión, para mandar el mapa al final
        punto = ((local.get("lat"), local.get("lng")) if recoge
                 else (sesion.get("lat"), sesion.get("lng")))

        etiqueta = (sesion.get("opcion_entrega_nombre") or "Punto de recogida"
                    if recoge else "Ubicación de entrega")

        sena = (local.get("referencia") if recoge else sesion.get("referencia")) or ""

        eliminar_sesion(telefono)

        # El enlace lleva el código del pedido: el cliente toca y entra, sin
        # teclear nada. Y es lo único que autoriza cambiar la entrega, así que
        # conviene que lo conserve.
        codigo_consulta = pedido.get("codigoConsulta")

        if codigo_consulta:
            seguimiento = (
                f"Sigue tu pedido aquí:\n"
                f"{url_tienda()}/mi-pedido?c={codigo_consulta}\n\n"
                f"_Guarda este mensaje: desde ese enlace puedes ver tu pedido y "
                f"corregir tus datos de entrega._"
            )
        else:
            seguimiento = (
                f"Puedes consultar el estado de tu pedido en:\n"
                f"{url_tienda()}/mi-pedido\n\n"
                f"Necesitarás tu número de pedido y los *últimos 4 dígitos de tu "
                f"número de WhatsApp*."
            )

        await enviar_mensaje(
            telefono,
            f"✅ ¡Pedido confirmado! Tu número de pedido es *#{pedido.get('numeroPedido', '')}*\n\n"
            f"{seguimiento}\n\n"
            f"Te avisamos cuando esté listo. ¡Gracias! 🙌"
            f"{recordatorio}"
        )

        # El mapa al final y no antes del resumen: lo último del chat es lo que
        # el cliente encuentra cuando vuelve a abrirlo, y es justo cuando lo
        # necesita —al salir a recoger, o al enseñarle a alguien a dónde llega
        # su pedido—. Antes quedaba enterrado bajo la confirmación.
        if punto[0] is not None:
            await enviar_ubicacion(
                telefono, punto[0], punto[1],
                nombre=etiqueta,
                direccion=(local.get("direccion") if recoge else sena) or ""
            )
    except Exception as e:
        print(f"ERROR creando el pedido: {e}")
        await enviar_mensaje(
            telefono,
            "Hubo un problema al confirmar tu pedido. Por favor intenta de nuevo."
        )

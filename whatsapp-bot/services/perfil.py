"""
El perfil del vendedor, y cómo se le cuenta al cliente.

El bot ya no tiene horarios ni condiciones de entrega escritos adentro: los lee
del perfil que cada vendedor llena en su panel. Si el perfil no está lleno, las
funciones de texto devuelven None y quien llama decide qué hacer (normalmente
pasarle el chat al vendedor, que es mejor que inventar un horario).
"""

import math
import time
from datetime import datetime, timedelta, timezone

import httpx

import config
from services.vendedores import vendedor_actual

_CABECERA_BOT = {"X-Bot-Key": config.BOT_API_KEY}


def _zona_centro():
    """
    La zona del centro de México.

    Se intenta con zoneinfo, pero Windows no trae base de datos de zonas y el
    paquete tzdata puede no estar instalado. En ese caso se usa UTC-6 fijo, que
    es correcto todo el año: México dejó el horario de verano en 2022.

    Importa acertarle, porque de esta hora depende si el bot le dice al cliente
    que hoy están abiertos.
    """
    try:
        from zoneinfo import ZoneInfo
        return ZoneInfo("America/Mexico_City")
    except Exception:
        return timezone(timedelta(hours=-6), "CST")


ZONA = _zona_centro()

# Domingo = 0, igual que DayOfWeek de .NET y que el campo Dia del backend
NOMBRES_DIA = ["Domingo", "Lunes", "Martes", "Miércoles", "Jueves", "Viernes", "Sábado"]

# Para leer, la semana empieza en lunes
ORDEN_SEMANA = [1, 2, 3, 4, 5, 6, 0]

# Caché en memoria del proceso. No va a Redis a propósito: el perfil se consulta
# muchas veces por conversación y cambia poco, así que un diccionario con
# caducidad basta y ahorra un viaje a Redis por pregunta.
_cache: dict[str, tuple[float, dict]] = {}
_VIDA = getattr(config, "VENDEDOR_CACHE_SEG", 300)


async def perfil_actual() -> dict | None:
    """
    El perfil del vendedor de ESTE chat, o None si no se pudo resolver.

    Devolver None cuando falla es deliberado: es preferible que el bot calle y
    pase el chat a que conteste con datos de otro negocio.
    """
    vendedor = await vendedor_actual()
    if not vendedor:
        return None

    vendedor_id = vendedor.get("id")
    if not vendedor_id:
        return None

    return await perfil_de(str(vendedor_id))


async def perfil_de(vendedor_id: str) -> dict | None:
    guardado = _cache.get(vendedor_id)
    if guardado and guardado[0] > time.monotonic():
        return guardado[1]

    url = f"{config.BACKEND_URL}/api/perfil-bot/por-vendedor/{vendedor_id}"

    async with httpx.AsyncClient(timeout=15) as client:
        try:
            response = await client.get(url, headers=_CABECERA_BOT)
        except httpx.HTTPError as e:
            print(f"ERROR perfil_de({vendedor_id}): {e}")
            return None

    if response.status_code == 404:
        return None

    if response.status_code != 200:
        print(f"ERROR perfil_de({vendedor_id}): "
              f"{response.status_code} {response.text[:200]}")
        return None

    try:
        perfil = response.json()
    except ValueError:
        return None

    _cache[vendedor_id] = (time.monotonic() + _VIDA, perfil)
    return perfil


def olvidar(vendedor_id: str | None = None) -> None:
    """
    Tira la caché. Se llama cuando el vendedor guarda su perfil, para que el
    cambio se note en el chat sin esperar a que caduque.
    """
    if vendedor_id:
        _cache.pop(vendedor_id, None)
    else:
        _cache.clear()


# ── Horarios en palabras ──────────────────────────────────────────────────────

def _hora(texto: str) -> str:
    """'09:00' → '9:00 am'. El cliente no lee horarios de 24 horas."""
    crudo = (texto or "").strip()
    if not crudo:
        return ""

    try:
        h, m = crudo.split(":")[:2]
        h, m = int(h), int(m)
    except (ValueError, IndexError):
        return crudo

    sufijo = "am" if h < 12 else "pm"
    h12 = h % 12 or 12
    return f"{h12}:{m:02d} {sufijo}"


def _rango(dia: dict) -> str:
    abre, cierra = _hora(dia.get("abre", "")), _hora(dia.get("cierra", ""))
    if abre and cierra:
        return f"{abre} a {cierra}"
    return abre or cierra or "horario por confirmar"


def _por_dia(horarios: list) -> dict[int, dict]:
    return {d.get("dia"): d for d in (horarios or []) if isinstance(d, dict)}


def _lineas_semana(horarios: list) -> list[str]:
    """
    Los siete días, juntando los seguidos que abren igual: 'Lunes a Viernes'
    en lugar de cinco renglones que dicen lo mismo.
    """
    dias = _por_dia(horarios)
    lineas: list[str] = []

    grupo: list[int] = []
    firma_grupo: tuple | None = None

    def cerrar():
        if not grupo:
            return
        d = dias.get(grupo[0], {})
        if len(grupo) == 1:
            etiqueta = NOMBRES_DIA[grupo[0]]
        else:
            etiqueta = f"{NOMBRES_DIA[grupo[0]]} a {NOMBRES_DIA[grupo[-1]]}"

        if d.get("abierto"):
            linea = f"{etiqueta}: {_rango(d)}"
            if d.get("aviso"):
                linea += f" ({d['aviso']})"
        else:
            linea = f"{etiqueta}: cerrado"
            if d.get("aviso"):
                linea += f" — {d['aviso']}"

        lineas.append(linea)

    for numero in ORDEN_SEMANA:
        d = dias.get(numero, {})
        firma = (bool(d.get("abierto")), d.get("abre", ""), d.get("cierra", ""),
                 d.get("aviso", ""))

        if firma == firma_grupo:
            grupo.append(numero)
        else:
            cerrar()
            grupo = [numero]
            firma_grupo = firma

    cerrar()
    return lineas


def _hoy(horarios: list, verbo: str = "abrimos", cerrado: str = "estamos cerrados") -> str:
    """
    Qué pasa hoy. Va primero en la respuesta porque es lo que casi siempre
    quiere saber quien pregunta "¿están abiertos?".

    El verbo se pasa porque el mismo cálculo sirve para el local ("abrimos") y
    para el reparto ("repartimos"), y decir "abrimos" de una entrega suena raro.
    """
    ahora = datetime.now(ZONA)
    numero = (ahora.weekday() + 1) % 7  # weekday(): lunes=0 → domingo=0
    dias = _por_dia(horarios)
    d = dias.get(numero)

    if not d:
        return ""

    if d.get("abierto"):
        texto = f"Hoy {NOMBRES_DIA[numero].lower()} {verbo} de {_rango(d)}."
        if d.get("aviso"):
            texto += f" {d['aviso']}"
        return texto

    # El aviso del vendedor manda: es lo que él quiso que se dijera hoy
    if d.get("aviso"):
        return f"Hoy {cerrado}. {d['aviso']}"
    return f"Hoy {cerrado}."


def _abierto_alguna_vez(horarios: list) -> bool:
    return any(d.get("abierto") for d in (horarios or []) if isinstance(d, dict))


def texto_horario(perfil: dict | None) -> str | None:
    """
    Respuesta a "¿a qué hora abren?". None si el perfil no tiene horarios: en ese
    caso quien llama pasa el chat en lugar de inventar.
    """
    if not perfil:
        return None

    locales = [l for l in (perfil.get("locales") or []) if isinstance(l, dict)]
    con_horario = [l for l in locales if _abierto_alguna_vez(l.get("horarios"))]

    partes: list[str] = []

    if len(con_horario) == 1:
        local = con_horario[0]
        hoy = _hoy(local.get("horarios"))
        if hoy:
            partes.append(f"🕐 {hoy}")
        partes.append("*Horario:*\n" + "\n".join(_lineas_semana(local.get("horarios"))))
        if local.get("direccion"):
            partes.append(f"📍 {local['direccion']}")

    elif len(con_horario) > 1:
        # Con varias sucursales hay que decir cuál es cuál, o el cliente
        # llega a la cerrada
        partes.append("🕐 *Nuestros horarios:*")
        for local in con_horario:
            bloque = f"*{local.get('nombre') or 'Sucursal'}*"
            if local.get("direccion"):
                bloque += f"\n📍 {local['direccion']}"
            bloque += "\n" + "\n".join(_lineas_semana(local.get("horarios")))
            partes.append(bloque)

    # Sin local con horario, el reparto puede llevar la respuesta
    entrega = perfil.get("horariosEntrega")
    if perfil.get("haceEntregas") and _abierto_alguna_vez(entrega):
        encabezado = "🚚 *Entregas a domicilio:*" if partes else "🚚 *Horario de entregas:*"
        partes.append(encabezado + "\n" + "\n".join(_lineas_semana(entrega)))

    if not partes:
        return None

    return "\n\n".join(partes)


# ── Entregas en palabras ──────────────────────────────────────────────────────

def _monto(valor) -> str:
    try:
        v = float(valor)
    except (TypeError, ValueError):
        return str(valor)
    return f"${v:,.0f}" if v == int(v) else f"${v:,.2f}"


def texto_entregas(perfil: dict | None, url_tienda: str = "") -> str | None:
    """Respuesta a "¿hacen entregas?". None si el perfil no dice nada del tema."""
    if not perfil:
        return None

    if not perfil.get("haceEntregas"):
        # No es una falta de datos: el vendedor dijo que no reparte, y eso ya es
        # una respuesta. Se ofrece el local como alternativa.
        locales = [l for l in (perfil.get("locales") or []) if isinstance(l, dict)]
        texto = "Por ahora no hacemos entregas a domicilio."

        if locales:
            principal = locales[0]
            texto += " Puedes pasar por tu pedido"
            if principal.get("direccion"):
                texto += f" a {principal['direccion']}"
            texto += "."
            if principal.get("referencia"):
                texto += f" ({principal['referencia']})"

        if url_tienda:
            texto += f"\n\nArma tu pedido aquí:\n{url_tienda}"
        return texto

    lineas = ["🚚 *Sí hacemos entregas a domicilio.*"]

    if perfil.get("zonaEntrega"):
        lineas.append(f"• Zona: {perfil['zonaEntrega']}")

    radio = radio_entrega_km(perfil)
    if radio:
        lineas.append(f"• Hasta {radio} km a la redonda")

    if perfil.get("costoEntrega"):
        lineas.append(f"• Costo: {perfil['costoEntrega']}")

    if perfil.get("pedidoMinimo"):
        lineas.append(f"• Pedido mínimo: {_monto(perfil['pedidoMinimo'])}")

    entrega = perfil.get("horariosEntrega")
    if _abierto_alguna_vez(entrega):
        hoy = _hoy(entrega, verbo="repartimos", cerrado="no hay reparto")
        if hoy:
            lineas.append(f"• {hoy}")
        lineas.append("\n*Días de reparto:*\n" + "\n".join(_lineas_semana(entrega)))

    if url_tienda:
        lineas.append(f"\nPara hacer tu pedido entra a la tienda y escoge tus productos:\n{url_tienda}")

    return "\n".join(lineas)


# ── Formas de pago ────────────────────────────────────────────────────────────

def texto_pagos(perfil: dict | None) -> str | None:
    if not perfil:
        return None

    formas = [f for f in (perfil.get("formasPago") or []) if f]
    if not formas:
        return None

    if len(formas) == 1:
        return f"💳 Aceptamos pago en {formas[0].lower()}."

    listado = ", ".join(f.lower() for f in formas[:-1])
    return f"💳 Aceptamos {listado} y {formas[-1].lower()}."


# ── Ubicación ─────────────────────────────────────────────────────────────────

def texto_ubicacion(perfil: dict | None) -> str | None:
    """Dónde está el negocio, con enlace al mapa cuando hay coordenadas."""
    if not perfil:
        return None

    locales = [l for l in (perfil.get("locales") or []) if isinstance(l, dict)]
    if not locales:
        return None

    bloques: list[str] = []
    varias = len(locales) > 1

    for local in locales:
        lineas: list[str] = []

        if varias:
            lineas.append(f"*{local.get('nombre') or 'Sucursal'}*")

        if local.get("direccion"):
            lineas.append(f"📍 {local['direccion']}")
        if local.get("referencia"):
            lineas.append(local["referencia"])
        if local.get("encargado"):
            lineas.append(f"Te atiende {local['encargado']}")

        lat, lng = local.get("latitud"), local.get("longitud")
        if lat is not None and lng is not None:
            # Se arma el enlace aquí y no se guarda uno: así sigue sirviendo
            # aunque el enlace original que pegó el vendedor se muera
            lineas.append(f"https://www.google.com/maps/search/?api=1&query={lat},{lng}")

        if lineas:
            bloques.append("\n".join(lineas))

    return "\n\n".join(bloques) if bloques else None


# ── El local donde se recoge ──────────────────────────────────────────────────

def local_de_opcion(perfil: dict | None, local_id=None, nombre: str = "") -> dict | None:
    """
    El local al que corresponde una opción de recogida.

    Se busca por id, que es lo que manda el backend. El nombre queda como
    respaldo para perfiles viejos cuyo local todavía no traía id: funciona,
    pero se rompe en cuanto el vendedor renombra una sucursal, así que no es
    el camino principal.
    """
    if not perfil:
        return None

    locales = [l for l in (perfil.get("locales") or []) if isinstance(l, dict)]
    if not locales:
        return None

    if local_id:
        buscado = str(local_id).lower()
        for local in locales:
            if str(local.get("id") or "").lower() == buscado:
                return local

    if nombre:
        limpio = nombre.strip().lower()
        for local in locales:
            if (local.get("nombre") or "").strip().lower() == limpio:
                return local

    return None


def punto_de_local(local: dict | None) -> tuple[float, float] | None:
    """Las coordenadas del local, para mandarle al cliente la tarjeta del mapa."""
    if not local:
        return None

    lat, lng = local.get("latitud"), local.get("longitud")
    if lat is None or lng is None:
        return None

    try:
        return float(lat), float(lng)
    except (TypeError, ValueError):
        return None


def texto_recogida(local: dict | None) -> str:
    """
    Dónde y cuándo recoger, con el horario REAL de ese local.

    El bot tenía "8:00 AM - 5:00 PM" escrito en el código, igual para todos los
    vendedores y todas las sucursales. Con dos locales que abren distinto, eso
    manda al cliente a una tienda cerrada con una hora que el bot se inventó.
    """
    if not local:
        return ""

    lineas: list[str] = []

    if local.get("direccion"):
        lineas.append(f"📍 {local['direccion']}")
    if local.get("referencia"):
        lineas.append(f"📌 {local['referencia']}")
    if local.get("encargado"):
        lineas.append(f"👤 Te atiende {local['encargado']}")

    horarios = local.get("horarios")
    if _abierto_alguna_vez(horarios):
        hoy = _hoy(horarios)
        if hoy:
            lineas.append(f"🕐 {hoy}")
        lineas.append("*Horario:*\n" + "\n".join(_lineas_semana(horarios)))

    # Un renglón en blanco entre dato y dato: son cuatro cosas distintas
    # (dónde, cómo reconocerlo, quién atiende, cuándo) y pegadas se leen como
    # un párrafo. Los días del horario sí van seguidos, porque son una lista.
    return "\n\n".join(lineas)


# ── ¿Abre ese día? ────────────────────────────────────────────────────────────

def _numero_de_dia(fecha) -> int:
    """weekday() cuenta lunes=0; aquí domingo=0, como el backend."""
    return (fecha.weekday() + 1) % 7


def dia_abierto(horarios: list | None, fecha) -> bool | None:
    """
    Si el local abre ese día. None cuando no hay horario configurado.

    La diferencia importa: False es "ese día está cerrado" y justifica pedirle
    al cliente otro día; None es "no lo sabemos", y ahí bloquear el pedido por
    un dato que el vendedor no llenó sería peor que dejarlo pasar.
    """
    if not _abierto_alguna_vez(horarios):
        return None

    dia = _por_dia(horarios).get(_numero_de_dia(fecha))

    return bool(dia and dia.get("abierto"))


def dias_abiertos_desde(horarios: list | None, desde, cuantos: int = 3) -> list[str]:
    """
    Los próximos días que sí abren, ya escritos: "sábado 29/11 (9:00 am a 8:00 pm)".

    Decirle al cliente "ese día cerramos" y nada más lo deja adivinando. Con
    las fechas concretas elige de un vistazo, que es lo que estaba haciendo
    cuando se topó con el día cerrado.
    """
    if not _abierto_alguna_vez(horarios):
        return []

    dias = _por_dia(horarios)
    encontrados: list[str] = []

    for salto in range(14):
        fecha = desde + timedelta(days=salto)
        d = dias.get(_numero_de_dia(fecha))

        if not (d and d.get("abierto")):
            continue

        nombre = NOMBRES_DIA[_numero_de_dia(fecha)].lower()
        encontrados.append(f"{nombre} {fecha.strftime('%d/%m')} ({_rango(d)})")

        if len(encontrados) == cuantos:
            break

    return encontrados


# ── Radio de reparto ──────────────────────────────────────────────────────────


def radio_entrega_km(perfil: dict | None) -> int | None:
    """Los kilómetros que reparte este vendedor, o None si no puso límite."""
    if not perfil:
        return None

    try:
        radio = int(perfil.get("radioEntregaKm") or 0)
    except (TypeError, ValueError):
        return None

    return radio if radio > 0 else None


def centro_reparto(perfil: dict | None) -> tuple[float, float] | None:
    """
    Desde dónde se mide el radio: el primer local con punto en el mapa.

    Es el local principal, de donde sale el repartidor. El backend ya manda
    solo los activos y en el orden que el vendedor acomodó, así que basta con
    tomar el primero que traiga coordenadas.
    """
    if not perfil:
        return None

    for local in (perfil.get("locales") or []):
        if not isinstance(local, dict):
            continue
        punto = punto_de_local(local)
        if punto:
            return punto

    return None


def distancia_km(lat1: float, lng1: float, lat2: float, lng2: float) -> float:
    """Distancia en línea recta entre dos puntos, en kilómetros (haversine)."""
    radio_tierra = 6371.0

    d_lat = math.radians(lat2 - lat1)
    d_lng = math.radians(lng2 - lng1)

    a = (math.sin(d_lat / 2) ** 2
         + math.cos(math.radians(lat1)) * math.cos(math.radians(lat2))
         * math.sin(d_lng / 2) ** 2)

    return radio_tierra * 2 * math.atan2(math.sqrt(a), math.sqrt(1 - a))


async def fuera_de_radio(lat, lng) -> float | None:
    """
    Los kilómetros a los que está ese punto si queda fuera del radio de reparto
    del vendedor de este chat. None cuando sí entra.

    También devuelve None en todos los casos en que no hay nada que medir: sin
    radio configurado, sin coordenadas, o sin un local con punto en el mapa.
    Un dato que falta no es motivo para rechazarle el pedido a un cliente; el
    vendedor ve la dirección en su panel y decide.
    """
    if lat is None or lng is None:
        return None

    perfil = await perfil_actual()

    radio = radio_entrega_km(perfil)
    if not radio:
        return None

    centro = centro_reparto(perfil)
    if not centro:
        return None

    try:
        distancia = distancia_km(centro[0], centro[1], float(lat), float(lng))
    except (TypeError, ValueError):
        return None

    return distancia if distancia > radio else None

"""Envío de mensajes por Evolution API.

La instancia sale del ContextVar que fija el webhook, así que cada vendedor
contesta desde su propio número sin que haya que pasarlo por todas las funciones.
"""

import httpx

import config
from state.contexto import instancia

_HEADERS = {
    "apikey": config.EVOLUTION_API_KEY,
    "Content-Type": "application/json",
}


def _url(inst: str) -> str:
    return f"{config.EVOLUTION_URL}/message/sendText/{inst}"


def _url_ubicacion(inst: str) -> str:
    return f"{config.EVOLUTION_URL}/message/sendLocation/{inst}"


async def enviar_mensaje(telefono: str, mensaje: str, instancia_nombre: str | None = None):
    """Envía y, si falla, lo registra sin interrumpir el flujo."""
    inst = instancia_nombre or instancia()
    payload = {"number": telefono, "text": mensaje}
    try:
        async with httpx.AsyncClient(timeout=15) as client:
            response = await client.post(_url(inst), json=payload, headers=_HEADERS)
            if response.status_code >= 400:
                print(f"ERROR ENVIANDO a '{telefono}' ({inst}): "
                      f"{response.status_code} {response.text[:300]}")
    except httpx.HTTPError as e:
        print(f"ERROR ENVIANDO a '{telefono}' ({inst}): {e}")


async def enviar_mensaje_estricto(telefono: str, mensaje: str, instancia_nombre: str | None = None):
    """Igual que enviar_mensaje, pero lanza error si Evolution rechaza el envío."""
    inst = instancia_nombre or instancia()
    async with httpx.AsyncClient(timeout=15) as client:
        response = await client.post(
            _url(inst), json={"number": telefono, "text": mensaje}, headers=_HEADERS
        )
        response.raise_for_status()


async def enviar_ubicacion(telefono: str, lat: float, lng: float,
                           nombre: str = "", direccion: str = "",
                           instancia_nombre: str | None = None) -> bool:
    """
    Manda un mensaje de tipo ubicación: WhatsApp lo dibuja como un mapa con el
    punto, no como un enlace.

    Un enlace de Google en un mensaje de texto se ve como una vista previa
    genérica de todo México, porque esa miniatura la decide Google. La tarjeta
    de ubicación la dibuja WhatsApp centrada en el punto, y al tocarla abre la
    navegación directo.

    La v2 de Evolution recibe los campos sueltos y la v1 los quiere anidados en
    locationMessage. Se intenta el formato nuevo y, solo si lo rechaza por
    formato, se reintenta con el viejo: así funciona sin preguntar la versión.

    Devuelve si se pudo enviar. Nunca lanza: una tarjeta que no llega no debe
    tumbar el pedido, porque la dirección ya va escrita en el resumen.
    """
    inst = instancia_nombre or instancia()

    nuevo = {
        "number": telefono,
        "latitude": float(lat),
        "longitude": float(lng),
        "name": nombre or "Ubicación de entrega",
        "address": direccion or "",
    }

    viejo = {
        "number": telefono,
        "locationMessage": {
            "name": nuevo["name"],
            "address": nuevo["address"],
            "latitude": nuevo["latitude"],
            "longitude": nuevo["longitude"],
        },
    }

    try:
        async with httpx.AsyncClient(timeout=15) as client:
            for payload in (nuevo, viejo):
                response = await client.post(
                    _url_ubicacion(inst), json=payload, headers=_HEADERS
                )

                if response.status_code < 400:
                    return True

                # Solo vale la pena reintentar si lo rechazó por el formato
                if response.status_code not in (400, 422):
                    break

            print(f"ERROR ENVIANDO UBICACIÓN a '{telefono}' ({inst}): "
                  f"{response.status_code} {response.text[:300]}")
    except httpx.HTTPError as e:
        print(f"ERROR ENVIANDO UBICACIÓN a '{telefono}' ({inst}): {e}")

    return False

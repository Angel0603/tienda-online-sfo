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

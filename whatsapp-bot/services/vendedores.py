"""
Resuelve a qué vendedor pertenece la instancia de Evolution que recibió el mensaje.

Antes había un solo vendedor y sus datos estaban fijos en el .env (VENDEDOR_ID y
VENDEDOR_AVISO_NUMERO). Con varios vendedores eso ya no sirve: cada uno tiene su
instancia, y el backend es quien sabe cuál es cuál.

Se guarda en Redis unos minutos para no consultar el backend en cada mensaje.
"""

import json

import httpx

import config
from state.session_store import r
from state.contexto import instancia

_PREFIJO = "vendedor:instancia:"


async def _consultar_backend(nombre_instancia: str) -> dict | None:
    url = f"{config.BACKEND_URL}/api/vendedores/por-instancia/{nombre_instancia}"
    try:
        async with httpx.AsyncClient(timeout=10) as client:
            resp = await client.get(url, headers={"X-Bot-Key": config.BOT_API_KEY})
    except httpx.HTTPError as e:
        print(f"ERROR consultando el vendedor de '{nombre_instancia}': {e}")
        return None

    if resp.status_code == 200:
        return resp.json()

    if resp.status_code == 404:
        print(f"AVISO: no hay vendedor activo para la instancia '{nombre_instancia}'")
    else:
        print(f"ERROR consultando el vendedor de '{nombre_instancia}': "
              f"{resp.status_code} {resp.text[:200]}")
    return None


async def vendedor_actual() -> dict | None:
    """
    Datos del vendedor dueño de la instancia de esta petición:
    {id, nombre, instancia, numeroAviso, activo}. None si no se pudo resolver.
    """
    nombre_instancia = instancia()
    clave = _PREFIJO + nombre_instancia

    try:
        guardado = r.get(clave)
    except Exception:
        guardado = None

    if guardado:
        try:
            return json.loads(guardado.decode() if isinstance(guardado, bytes) else guardado)
        except (ValueError, AttributeError):
            pass

    datos = await _consultar_backend(nombre_instancia)
    if datos is None:
        return None

    try:
        r.set(clave, json.dumps(datos), ex=config.VENDEDOR_CACHE_SEG)
    except Exception as e:
        print(f"AVISO: no se pudo cachear el vendedor de '{nombre_instancia}': {e}")

    return datos


async def vendedor_id() -> str | None:
    """Id del vendedor, para crear el pedido a su nombre."""
    datos = await vendedor_actual()
    return datos.get("id") if datos else None


def con_lada(numero: str) -> str:
    """
    Formato que espera Evolution: lada de país más el número.

    El backend guarda los teléfonos normalizados a 10 dígitos, pero Evolution
    necesita el número completo. Sin esto el envío se va a un número que no
    existe y el aviso nunca llega.
    """
    digitos = "".join(c for c in str(numero or "") if c.isdigit())
    if len(digitos) == 10:
        return "52" + digitos
    return digitos


async def numero_aviso() -> str:
    """
    Número de WhatsApp, ya con lada, al que se le manda el resumen cuando el chat
    pasa al vendedor.

    Cadena vacía cuando no hay a quién avisar: o no se pudo resolver el vendedor,
    o el backend decidió que no hace falta porque el vendedor atiende desde el
    mismo WhatsApp del negocio.
    """
    datos = await vendedor_actual()
    if not datos:
        return ""

    numero = con_lada(datos.get("numeroAviso", ""))
    return numero if len(numero) >= 12 else ""


async def nombre_vendedor() -> str:
    datos = await vendedor_actual()
    return datos.get("nombre", "") if datos else ""


def olvidar(nombre_instancia: str | None = None) -> None:
    """
    Borra la caché de una instancia.

    Hace falta tras cambiar algo del vendedor en el panel: mientras no caduque,
    el bot seguiría usando los datos viejos, por ejemplo el número de avisos
    anterior.
    """
    try:
        r.delete(_PREFIJO + (nombre_instancia or instancia()))
    except Exception:
        pass

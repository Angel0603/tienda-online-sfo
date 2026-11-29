"""
Los números que un vendedor dejó de atender.

El bot lo consulta antes de contestar cualquier mensaje, así que no puede ser
una llamada al backend por mensaje: se guarda la lista en memoria y se refresca
cada tanto. Las listas son de unos cuantos números —quien bloquea, bloquea a
dos o tres—, así que tenerla entera en memoria no cuesta nada.
"""

import time

from services.backend_client import get_bloqueados
from services.vendedores import vendedor_actual

# Un minuto. Es el retraso con que un bloqueo empieza a surtir efecto, y está
# bien: lo que importa es que el troll deje de ser atendido, no el segundo
# exacto en que deja de serlo. Un desbloqueo tarda lo mismo en notarse.
VIGENCIA = 60

# instancia o vendedor -> (lista, momento en que se pidió)
_cache: dict[str, tuple[set[str], float]] = {}


def _solo_digitos(numero: str) -> str:
    return "".join(c for c in (numero or "") if c.isdigit())


async def esta_bloqueado(telefono: str) -> bool:
    """
    True si este vendedor dejó de atender a ese número.

    Ante cualquier duda devuelve False: si el backend no contesta, el bot
    atiende. Dejar de responderle a todo el mundo porque falló una consulta
    sería mucho peor que contestarle una vez a alguien bloqueado.
    """
    vendedor = await vendedor_actual()
    if not vendedor or not vendedor.get("id"):
        return False

    clave = str(vendedor["id"])
    ahora = time.time()

    guardado = _cache.get(clave)
    if guardado and ahora - guardado[1] < VIGENCIA:
        numeros = guardado[0]
    else:
        lista = await get_bloqueados(clave)

        if lista is None:
            # No se pudo preguntar: se usa lo último que se supo, y si no hay
            # nada, se atiende
            return bool(guardado and _solo_digitos(telefono) in guardado[0])

        numeros = {_solo_digitos(t) for t in lista}
        _cache[clave] = (numeros, ahora)

    return _solo_digitos(telefono) in numeros


def olvidar():
    """Tira la cache. Para las pruebas y para forzar un refresco."""
    _cache.clear()

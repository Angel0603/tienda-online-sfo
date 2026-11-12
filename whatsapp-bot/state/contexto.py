from contextvars import ContextVar

import config

_instancia: ContextVar = ContextVar("instancia", default=None)


def fijar_instancia(nombre: str | None) -> None:
    """Se llama una vez por petición: todo lo que corra después usa esta instancia."""
    _instancia.set(nombre or None)


def instancia() -> str:
    """
    Instancia de Evolution de esta petición. Fuera de una petición (scripts,
    pruebas) cae en la del .env. Es la clave de todo lo que separa a un vendedor
    de otro: sesiones y pausas en Redis, envíos, y la resolución del vendedor.
    """
    return _instancia.get() or config.EVOLUTION_INSTANCE_NAME

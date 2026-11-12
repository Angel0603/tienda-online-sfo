"""Enlace público de la tienda, para ponerlo en los mensajes del bot."""

import config


def url_tienda() -> str:
    """TIENDA_URL del .env (ej. https://mitienda.com). Sin diagonal final."""
    return config.TIENDA_URL

"""
Único lugar donde se lee el .env.

El .env sigue siendo el que guarda los secretos y sigue fuera de git; este archivo
solo los lee una vez y los expone como constantes, para que los demás módulos no
tengan que llamar a load_dotenv() ni a os.getenv() por su cuenta.

Este archivo SÍ va a git: no contiene ningún valor secreto, solo los nombres de las
variables y valores por omisión de desarrollo (direcciones locales, nada sensible).
"""

import os
import sys
from dotenv import load_dotenv

load_dotenv()


def _texto(nombre: str, por_omision: str = "") -> str:
    return (os.getenv(nombre) or por_omision).strip()


def _entero(nombre: str, por_omision: int) -> int:
    valor = (os.getenv(nombre) or "").strip()
    try:
        return int(valor) if valor else por_omision
    except ValueError:
        return por_omision


# ── Entorno ───────────────────────────────────────────────────────────────────
# "desarrollo" o "produccion". En producción el bot no arranca si falta una clave.
ENTORNO = _texto("ENTORNO", "desarrollo").lower()
ES_PRODUCCION = ENTORNO.startswith("prod")

# ── Backend .NET ──────────────────────────────────────────────────────────────
BACKEND_URL = _texto("BACKEND_URL", "http://localhost:5000").rstrip("/")

# ── Evolution API (WhatsApp) ──────────────────────────────────────────────────
EVOLUTION_URL = _texto("EVOLUTION_URL", "http://localhost:8080").rstrip("/")
EVOLUTION_API_KEY = _texto("EVOLUTION_API_KEY")

# Instancia por omisión: solo se usa fuera de una petición del webhook (scripts,
# pruebas). En una petición real la instancia viene en data.instance y la fija
# state.contexto, porque cada vendedor tiene la suya.
EVOLUTION_INSTANCE_NAME = _texto("EVOLUTION_INSTANCE_NAME", "tienda-local")

# ── Redis ─────────────────────────────────────────────────────────────────────
REDIS_URL = _texto("REDIS_URL", "redis://localhost:6379")

# ── Claves del propio bot ─────────────────────────────────────────────────────
# Token que Evolution manda en la URL del webhook.
BOT_WEBHOOK_TOKEN = _texto("BOT_WEBHOOK_TOKEN")
# Clave compartida con el backend: la pide /avisos y la manda el bot en X-Bot-Key.
BOT_API_KEY = _texto("BOT_API_KEY")
BOT_PORT = _entero("BOT_PORT", 8000)

# ── Tienda ────────────────────────────────────────────────────────────────────
TIENDA_URL = _texto("TIENDA_URL", "http://localhost:4200").rstrip("/")

# ── Caché de vendedores ───────────────────────────────────────────────────────
# Segundos que se guarda en Redis la relación instancia → vendedor.
VENDEDOR_CACHE_SEG = _entero("VENDEDOR_CACHE_SEG", 300)


# NOTA: VENDEDOR_ID y VENDEDOR_AVISO_NUMERO ya no se leen del .env. Con varios
# vendedores dejaron de ser fijos: se resuelven por instancia contra el backend,
# en services/vendedores.py. Puedes borrarlos del .env.


# ── Comprobación al arrancar ──────────────────────────────────────────────────

CLAVES_OBLIGATORIAS = ("BOT_WEBHOOK_TOKEN", "BOT_API_KEY", "EVOLUTION_API_KEY")


def verificar() -> None:
    """
    Avisa si falta una clave. En producción corta el arranque: es preferible que el
    bot no levante a que levante con la cadena vacía y acepte webhooks sin token.
    """
    faltantes = [n for n in CLAVES_OBLIGATORIAS if not globals().get(n)]
    if not faltantes:
        return

    lista = ", ".join(faltantes)
    if ES_PRODUCCION:
        print(f"ERROR: faltan estas variables en el .env: {lista}", file=sys.stderr)
        sys.exit(1)

    print(f"AVISO: faltan estas variables en el .env: {lista}. "
          f"El bot arranca porque ENTORNO={ENTORNO}, pero esas rutas quedan sin proteger.",
          file=sys.stderr)

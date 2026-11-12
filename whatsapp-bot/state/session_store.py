import redis
import json
import os
from dotenv import load_dotenv
from state.contexto import instancia

load_dotenv()

REDIS_URL = os.getenv("REDIS_URL")

r = redis.from_url(REDIS_URL)

EXPIRACION = 60 * 60  # 1 hora


def _clave(telefono: str) -> str:
    return f"sesion:{instancia()}:{telefono}"


def obtener_sesion(telefono: str) -> dict:
    data = r.get(_clave(telefono))
    if data:
        return json.loads(data)
    return {}


def guardar_sesion(telefono: str, sesion: dict):
    r.set(_clave(telefono), json.dumps(sesion), ex=EXPIRACION)


def eliminar_sesion(telefono: str):
    r.delete(_clave(telefono))

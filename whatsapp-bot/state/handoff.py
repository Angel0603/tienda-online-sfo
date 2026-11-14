import re
from state.session_store import r
from state.contexto import instancia

PAUSA_SEG = 12 * 60 * 60      # el bot se calla 12 h tras pasar el chat al vendedor
AVISO_SEG = 48 * 60 * 60      # una respuesta dentro de 48 h de un aviso se considera respuesta al aviso
FALLOS_SEG = 30 * 60          # los "no entendí" seguidos se cuentan dentro de 30 min
COOLDOWN_SEG = 120            # nunca dos mensajes de "no entendí" en menos de 2 min


def _k(tipo: str, telefono: str) -> str:
    return f"{tipo}:{instancia()}:{telefono}"


# ── Pausa (traspaso al vendedor) ─────────────────────────
def en_pausa(telefono: str) -> bool:
    return bool(r.exists(_k("pausa", telefono)))


def pausar(telefono: str) -> None:
    r.set(_k("pausa", telefono), "1", ex=PAUSA_SEG)


def reactivar(telefono: str) -> None:
    """
    Devuelve el chat al bot.

    Borra también el aviso, no solo la pausa. Antes no lo hacía, y el resultado
    era un bucle: el cliente escribía "menú", el bot despertaba, y al mensaje
    siguiente el aviso vigente (que dura 48 h) lo volvía a traspasar. Cada
    "menú" duraba exactamente un mensaje.

    Si alguien pide volver al bot, es que ya no está en la conversación con el
    vendedor, así que el aviso dejó de aplicar.
    """
    r.delete(
        _k("pausa", telefono),
        _k("fallos", telefono),
        _k("aviso", telefono),
    )


# ── Avisos enviados por el vendedor ──────────────────────
def registrar_aviso(telefono: str, texto: str = "") -> None:
    m = re.search(r"#(\d+)", texto)
    r.set(_k("aviso", telefono), m.group(1) if m else "-", ex=AVISO_SEG)


def info_aviso(telefono: str):
    v = r.get(_k("aviso", telefono))
    if v is None:
        return None
    v = v.decode() if isinstance(v, bytes) else str(v)
    return {"pedido": None if v == "-" else v}


# ── Mensajes "no entendí" ────────────────────────────────
def contar_fallo(telefono: str) -> int:
    k = _k("fallos", telefono)
    n = r.incr(k)
    r.expire(k, FALLOS_SEG)
    return int(n)


def reiniciar_fallos(telefono: str) -> None:
    r.delete(_k("fallos", telefono))


def puede_responder_fallback(telefono: str) -> bool:
    return bool(r.set(_k("cooldown", telefono), "1", nx=True, ex=COOLDOWN_SEG))

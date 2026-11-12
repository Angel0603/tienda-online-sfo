"""Guarda los mensajes que el bot no entendió, para mejorarlo con datos reales."""
import json
import os
from datetime import datetime, timedelta, timezone
from state.contexto import instancia
from services.texto import normalizar

RUTA = os.getenv("NO_ENTENDIDOS_RUTA") or os.path.join(
    os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "logs", "no_entendidos.jsonl"
)


def registrar_no_entendido(telefono: str, texto: str, motivo: str) -> None:
    """Una línea JSON por mensaje. Del teléfono solo se guardan los últimos 4 dígitos."""
    try:
        os.makedirs(os.path.dirname(RUTA), exist_ok=True)
        registro = {
            "fecha": datetime.now(timezone(timedelta(hours=-6))).isoformat(timespec="seconds"),
            "instancia": instancia(),
            "cliente": "..." + str(telefono)[-4:],
            "motivo": motivo,
            "texto": (texto or "")[:500],
            "normalizado": normalizar(texto or "")[:500],
        }
        with open(RUTA, "a", encoding="utf-8") as f:
            f.write(json.dumps(registro, ensure_ascii=False) + "\n")
    except Exception as e:
        print(f"No se pudo registrar el mensaje no entendido: {e}")

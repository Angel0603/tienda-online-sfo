from fastapi import FastAPI, Request, HTTPException
import hmac
import uvicorn

import config
from handlers.mensaje_handler import manejar_mensaje
from state.session_store import r
from state.contexto import fijar_instancia
from state.handoff import registrar_aviso
from services.evolution_client import enviar_mensaje_estricto

config.verificar()

app = FastAPI()

# Tipos de mensaje que no son texto
MULTIMEDIA = {
    "audioMessage": "audio",
    "imageMessage": "foto",
    "videoMessage": "video",
    "stickerMessage": "sticker",
    "documentMessage": "documento",
    "documentWithCaptionMessage": "documento",
}

# Mensajes que vienen dentro de otro "message" (chats temporales, ver una vez, editados)
ENVOLTURAS = ("ephemeralMessage", "viewOnceMessage", "viewOnceMessageV2",
              "documentWithCaptionMessage", "editedMessage")


def desenvolver(msg: dict) -> dict:
    for _ in range(4):
        for w in ENVOLTURAS:
            interno = msg.get(w)
            if isinstance(interno, dict) and isinstance(interno.get("message"), dict):
                msg = interno["message"]
                break
        else:
            break
    return msg


def telefono_desde_key(key: dict) -> str:
    """Número del cliente. Ignora grupos y usa remoteJidAlt si remoteJid viene como @lid."""
    for campo in ("remoteJid", "remoteJidAlt"):
        jid = key.get(campo) or ""
        if jid.endswith("@s.whatsapp.net"):
            return jid.split("@")[0]
    return ""


@app.get("/")
async def root():
    return {"status": "Bot corriendo"}


@app.post("/webhook/mensaje")
async def webhook_mensaje(request: Request):
    token = config.BOT_WEBHOOK_TOKEN
    recibido = request.query_params.get("token", "")
    if not token or not hmac.compare_digest(recibido, token):
        raise HTTPException(status_code=401, detail="No autorizado")
    try:
        data = await request.json()

        if data.get("event", "") != "messages.upsert":
            return {"status": "ignorado"}

        # Instancia de Evolution que recibió el mensaje (un vendedor = una instancia).
        # Todo lo que corre después depende de esto: a nombre de quién se crea el
        # pedido, a qué número van los avisos y desde qué número contesta el bot.
        instancia_nombre = data.get("instance")
        fijar_instancia(instancia_nombre)

        mensajes = data.get("data") or {}
        if not mensajes:
            return {"status": "sin datos"}

        key = mensajes.get("key") or {}
        if key.get("fromMe"):
            return {"status": "mensaje propio ignorado"}

        msg = desenvolver(mensajes.get("message") or {})

        telefono = telefono_desde_key(key)
        push_name = mensajes.get("pushName", "") or ""

        mensaje = msg.get("conversation") or \
                  (msg.get("extendedTextMessage") or {}).get("text", "") or ""

        # Una foto o video con texto (caption) se trata como mensaje de texto
        multimedia = None
        for tipo, nombre in MULTIMEDIA.items():
            contenido = msg.get(tipo)
            if isinstance(contenido, dict):
                caption = contenido.get("caption", "") or ""
                if caption and not mensaje:
                    mensaje = caption
                elif not caption:
                    multimedia = nombre
                break

        # Ubicación (pin o tiempo real)
        ubicacion = None
        loc = msg.get("locationMessage") or msg.get("liveLocationMessage")
        if isinstance(loc, dict) and loc.get("degreesLatitude") is not None \
                and loc.get("degreesLongitude") is not None:
            ubicacion = {
                "lat": loc["degreesLatitude"],
                "lng": loc["degreesLongitude"],
                "nombre": loc.get("name", "") or "",
                "direccion": loc.get("address", "") or "",
                "en_vivo": "liveLocationMessage" in msg
            }

        if not telefono or (not mensaje and not ubicacion and not multimedia):
            if telefono:
                print("MENSAJE NO RECONOCIDO:", list(msg.keys()))
            return {"status": "datos incompletos"}

        # Deduplicación: ignorar si ya procesamos este mensaje.
        # La clave lleva la instancia porque los ids de Evolution solo son únicos
        # dentro de cada una.
        mensaje_id = key.get("id", "")
        if mensaje_id:
            clave_dedup = f"dedup:{instancia_nombre or '-'}:{mensaje_id}"
            if r.get(clave_dedup):
                return {"status": "duplicado ignorado"}
            r.set(clave_dedup, "1", ex=60)  # expira en 60 segundos

        await manejar_mensaje(telefono, mensaje, push_name, ubicacion, multimedia)

        return {"status": "ok"}

    except Exception as e:
        print(f"Error en webhook: {e}")
        import traceback
        traceback.print_exc()
        return {"status": "error", "detalle": str(e)}


@app.post("/avisos")
async def enviar_aviso(request: Request):
    clave = config.BOT_API_KEY
    if not clave or not hmac.compare_digest(request.headers.get("x-bot-key", ""), clave):
        raise HTTPException(status_code=401, detail="No autorizado")

    data = await request.json()
    telefono = "".join(c for c in str(data.get("telefono", "")) if c.isdigit())
    texto = str(data.get("texto", "")).strip()
    if not telefono or not texto:
        raise HTTPException(status_code=400, detail="Faltan datos")

    # El backend manda la instancia del vendedor que escribió el aviso, para que
    # salga desde su número. Sin ella no se envía: es peor mandarlo desde el
    # número equivocado que no mandarlo.
    instancia_nombre = data.get("instancia")
    if not instancia_nombre:
        raise HTTPException(status_code=400, detail="Falta la instancia del vendedor")
    fijar_instancia(instancia_nombre)

    try:
        await enviar_mensaje_estricto(telefono, texto)
    except Exception as e:
        print(f"Error enviando aviso a {telefono}: {e}")
        raise HTTPException(status_code=502, detail="No se pudo enviar")

    # Si el cliente contesta en las próximas 48 h, el bot lo pasa directo al vendedor
    registrar_aviso(telefono, texto)
    return {"status": "enviado"}


if __name__ == "__main__":
    uvicorn.run("main:app", host="0.0.0.0", port=config.BOT_PORT,
                reload=True, access_log=False)

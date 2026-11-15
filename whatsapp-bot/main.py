from fastapi import FastAPI, Request, HTTPException
import hmac
import uvicorn

import config
from handlers.mensaje_handler import manejar_mensaje
from state.session_store import r
from state.contexto import fijar_instancia
from state.handoff import registrar_aviso, reactivar, en_pausa
from services.evolution_client import enviar_mensaje, enviar_mensaje_estricto
from services.perfil import olvidar as olvidar_perfil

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


def _clave_valida(recibida: str) -> bool:
    """Compara la clave del backend en tiempo fijo."""
    esperada = config.BOT_API_KEY
    return bool(esperada) and hmac.compare_digest(recibida or "", esperada)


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
    if not _clave_valida(request.headers.get("x-bot-key", "")):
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


@app.post("/reactivar")
async def reactivar_chat(request: Request):
    """
    Devuelve el chat al bot antes de que se cumplan las 12 horas de pausa.

    Lo llama el vendedor desde su panel, cuando terminó de atender a alguien.
    Sin esto, el bot queda callado con ese cliente aunque el vendedor ya haya
    cerrado la conversación, y el cliente solo puede despertarlo escribiendo
    "menú", palabra que el bot mencionó una sola vez y que casi nadie recuerda.
    """
    if not _clave_valida(request.headers.get("x-bot-key", "")):
        raise HTTPException(status_code=401, detail="No autorizado")

    data = await request.json()
    telefono = "".join(c for c in str(data.get("telefono", "")) if c.isdigit())
    instancia_nombre = data.get("instancia")

    if not telefono:
        raise HTTPException(status_code=400, detail="Falta el teléfono")
    if not instancia_nombre:
        raise HTTPException(status_code=400, detail="Falta la instancia del vendedor")

    fijar_instancia(instancia_nombre)

    estaba_pausado = en_pausa(telefono)
    reactivar(telefono)

    # Solo se avisa al cliente si el bot estaba callado de verdad. Si no lo
    # estaba, un mensaje de "ya volví" aparecería de la nada en su chat.
    if estaba_pausado:
        try:
            await enviar_mensaje(
                telefono,
                "Hola de nuevo 😊 Ya puedo ayudarte otra vez por aquí.\n\n"
                "Escríbeme si necesitas algo, o haz tu pedido desde la tienda."
            )
        except Exception as e:
            print(f"AVISO: no se pudo avisar a {telefono} de la reactivación: {e}")

    return {"status": "reactivado", "estaba_pausado": estaba_pausado}


@app.post("/perfil-cambio")
async def perfil_cambio(request: Request):
    """
    Tira la copia en memoria del perfil de un vendedor.

    El bot guarda el perfil unos minutos para no pedirlo en cada pregunta. Lo
    llama el backend cuando el vendedor guarda su perfil, para que el horario
    nuevo valga desde el siguiente mensaje y no dentro de cinco minutos.
    """
    if not _clave_valida(request.headers.get("x-bot-key", "")):
        raise HTTPException(status_code=401, detail="No autorizado")

    data = await request.json()
    vendedor_id = str(data.get("vendedorId") or "").strip()

    olvidar_perfil(vendedor_id or None)

    return {"status": "ok"}


if __name__ == "__main__":
    uvicorn.run("main:app", host="0.0.0.0", port=config.BOT_PORT,
                reload=True, access_log=False)

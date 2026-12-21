#!/usr/bin/env bash
#
# Respaldo diario de las bases de datos.
#
# Vuelca Postgres a un archivo comprimido, conserva los últimos días, y si
# hay un destino remoto configurado, sube una copia fuera del servidor.
#
# Lo de "fuera del servidor" no es un adorno: un respaldo guardado en el mismo
# disco que los datos no sirve de nada el día que falle ese disco. Cubre el
# error humano, que es el caso más común, pero no la pérdida de la máquina.
#
# Instalación (en el servidor):
#   sudo cp respaldo.sh /opt/tienda/respaldo.sh
#   sudo chmod +x /opt/tienda/respaldo.sh
#   crontab -e   →   30 3 * * * /opt/tienda/respaldo.sh
#
# A las 3:30 de la mañana: ya no hay pedidos y nadie nota la carga.

set -euo pipefail

CARPETA_PROYECTO="/opt/tienda"
CARPETA_RESPALDOS="/opt/respaldos"
DIAS_A_CONSERVAR=7

# Destino remoto de rclone, por ejemplo "drive:RespaldosTiendaSFO".
# Vacío = solo copia local.
DESTINO_REMOTO="${DESTINO_REMOTO:-}"

COMPOSE="docker compose -f $CARPETA_PROYECTO/docker-compose.prod.yml"
FECHA=$(date +%Y-%m-%d_%H%M)
REGISTRO="$CARPETA_RESPALDOS/respaldo.log"

mkdir -p "$CARPETA_RESPALDOS"

anotar() {
  echo "[$(date '+%Y-%m-%d %H:%M:%S')] $*" | tee -a "$REGISTRO"
}

# Las credenciales viven en el .env del proyecto, no repetidas aquí
set -a
# shellcheck disable=SC1091
source "$CARPETA_PROYECTO/.env"
set +a

anotar "Iniciando respaldo."

# ── La base de la tienda ────────────────────────────────────────────────────
#
# Es lo único verdaderamente irremplazable: pedidos, clientes con sus
# direcciones, productos. El código está en GitHub y las fotos en Cloudinary.

ARCHIVO="$CARPETA_RESPALDOS/tienda_${FECHA}.sql.gz"

if $COMPOSE exec -T postgres \
     pg_dump -U "$POSTGRES_USER" -d "$POSTGRES_DB" --clean --if-exists \
   | gzip -9 > "$ARCHIVO"
then
  # Un pg_dump que falla a la mitad deja un .gz pequeño y válido: por eso se
  # revisa el tamaño además del código de salida
  TAMANO=$(stat -c%s "$ARCHIVO")
  if [ "$TAMANO" -lt 1024 ]; then
    anotar "ERROR: el respaldo salió de solo $TAMANO bytes. Algo falló."
    rm -f "$ARCHIVO"
    exit 1
  fi
  anotar "Listo: $(basename "$ARCHIVO") ($(numfmt --to=iec "$TAMANO"))"
else
  anotar "ERROR: pg_dump falló."
  rm -f "$ARCHIVO"
  exit 1
fi

# ── Fuera del servidor ──────────────────────────────────────────────────────

if [ -n "$DESTINO_REMOTO" ] && command -v rclone >/dev/null 2>&1; then
  if rclone copy "$ARCHIVO" "$DESTINO_REMOTO" --quiet; then
    anotar "Subido a $DESTINO_REMOTO"
  else
    # No se aborta: la copia local ya existe, y perder la subida de un día
    # es mucho menos grave que no tener respaldo
    anotar "AVISO: no se pudo subir a $DESTINO_REMOTO. La copia local sí quedó."
  fi

  # En el remoto se conservan más días: allá el espacio no es el problema
  rclone delete "$DESTINO_REMOTO" --min-age 30d --quiet 2>/dev/null || true
fi

# ── Limpieza local ──────────────────────────────────────────────────────────

ANTES=$(find "$CARPETA_RESPALDOS" -name "tienda_*.sql.gz" | wc -l)
find "$CARPETA_RESPALDOS" -name "tienda_*.sql.gz" -mtime "+$DIAS_A_CONSERVAR" -delete
DESPUES=$(find "$CARPETA_RESPALDOS" -name "tienda_*.sql.gz" | wc -l)

[ "$ANTES" -ne "$DESPUES" ] && anotar "Borrados $((ANTES - DESPUES)) respaldos viejos."

anotar "Terminado. $DESPUES copias locales."

"""
Coordenadas a partir de lo que el cliente pega en el chat.

La gente comparte su ubicación de tres maneras y las tres tienen que funcionar:
el mensaje de ubicación de WhatsApp (ese no pasa por aquí), un enlace corto de
"Compartir" de Google Maps, y un enlace largo copiado de la barra del
navegador. Los enlaces cortos no traen coordenadas: hay que seguir su
redirección para llegar al largo.

Dentro de los largos hay dos familias que se ven distintas. La de un *lugar*
—un negocio, una calle con número— trae el tramo `@21.175,-98.590,17z`. La de
un *pin suelto*, que es lo que sale cuando alguien mantiene apretado un punto
del mapa, no trae `@` en ninguna parte: las coordenadas están en el blob
`data=` como `!3d21.175!4d-98.590` y en el nombre del sitio, en grados,
minutos y segundos. Las dos se leen aquí.
"""

import re
from urllib.parse import urlparse, parse_qs, unquote, urljoin

import httpx

NUM = r"-?\d+(?:\.\d+)?"

# Enlaces con https:// (se permite el apóstrofo: aparece en enlaces de Google como 21°10'21"N)
URL_HTTP = re.compile(r"https?://[^\s<>\"]+", re.IGNORECASE)

# Enlaces sin https://, solo de hosts de mapas conocidos
URL_SIN_ESQUEMA = re.compile(
    r"\b(?:maps\.app\.goo\.gl|goo\.gl/maps|maps\.apple\.com|(?:www\.)?waze\.com"
    r"|(?:www\.)?openstreetmap\.org|(?:www\.|maps\.)?google\.[a-z.]+/maps)[^\s<>\"]*",
    re.IGNORECASE,
)

# Sin un navegador reconocible, Google contesta una página de consentimiento
# en vez de redirigir
CABECERAS = {
    "User-Agent": ("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 "
                   "(KHTML, like Gecko) Chrome/122.0 Safari/537.36"),
    "Accept-Language": "es-MX,es;q=0.9",
}

# Lo más que se lee de la página final cuando las coordenadas no venían en la
# URL. Alcanza de sobra: van en la primera parte del HTML.
MAX_BYTES_HTML = 400_000


def _es_dominio(host: str, dominio: str) -> bool:
    return host == dominio or host.endswith("." + dominio)


def _encontrar_enlaces(texto: str) -> list[str]:
    enlaces = [m.group(0) for m in URL_HTTP.finditer(texto)]
    sin_http = URL_HTTP.sub(" ", texto)
    enlaces += ["https://" + m.group(0) for m in URL_SIN_ESQUEMA.finditer(sin_http)]
    return [e.rstrip(".,;:!?)]»'") for e in enlaces]


def quitar_enlaces(texto: str) -> str:
    texto = URL_HTTP.sub("", texto)
    texto = URL_SIN_ESQUEMA.sub("", texto)
    return re.sub(r"\s+", " ", texto).strip(" ,;:-'\"")


def _tipo_host(url: str):
    p = urlparse(url)
    host = (p.hostname or "").lower()
    ruta = p.path or ""

    if host == "maps.app.goo.gl":
        return "corto"
    if host == "goo.gl" and ruta.startswith("/maps"):
        return "corto"
    if host == "maps.apple.com":
        return "apple"
    if host in ("waze.com", "www.waze.com", "ul.waze.com"):
        return "waze"
    if host in ("openstreetmap.org", "www.openstreetmap.org"):
        return "osm"
    if (_es_dominio(host, "google.com") or _es_dominio(host, "google.com.mx")) \
       and (host.startswith("maps.") or ruta.startswith("/maps")):
        return "google"
    return None


def _validas(lat: float, lng: float) -> bool:
    return -90 <= lat <= 90 and -180 <= lng <= 180 and not (lat == 0 and lng == 0)


def _punto(lat, lng):
    """El par si es un punto creíble del planeta, o None."""
    try:
        lat, lng = float(lat), float(lng)
    except (TypeError, ValueError):
        return None

    return (lat, lng) if _validas(lat, lng) else None


def _par(valor: str):
    """Un "lat,lng" suelto, como viene en ?q= o ?ll=."""
    m = re.fullmatch(rf"\s*({NUM})\s*,\s*\+?\s*({NUM})\s*", valor or "")
    return _punto(m.group(1), m.group(2)) if m else None


# ── Los patrones, en orden de qué tan exacto es cada uno ──────────────────────
#
# !3d!4d es el punto marcado. La @ es el centro de la vista, que casi siempre
# coincide pero puede estar corrido si el usuario movió el mapa antes de
# copiar. Por eso el blob va primero.
PATRONES = (
    rf"!3d({NUM})!4d({NUM})",
    rf"@({NUM}),\s*({NUM})",
    rf"/search/({NUM}),\s*\+?\s*({NUM})",
    rf"/dir/[^/@]*/({NUM}),\s*\+?\s*({NUM})",
    rf"[?&#](?:ll|sll|q|query|center|destination|daddr)=({NUM}),\s*\+?\s*({NUM})",
)

# 21°10'30.2"N — el nombre que Google le pone a un pin suelto. Los segundos y
# las comillas son opcionales porque no todas las apps los escriben igual.
DMS = re.compile(
    r"(\d{1,3})\s*°\s*(\d{1,2})\s*[']\s*(?:(\d{1,2}(?:[.,]\d+)?)\s*[\"″])?\s*([NSEWO])",
    re.IGNORECASE,
)


def _de_dms(texto: str):
    """
    Coordenadas escritas en grados, minutos y segundos.

    Es la red de abajo para los pines sueltos: aunque Google cambie el formato
    del blob `data=`, el nombre del sitio sigue siendo las coordenadas en DMS,
    y de ahí se pueden reconstruir.
    """
    lat = lng = None

    for grados, minutos, segundos, rumbo in DMS.findall(texto):
        valor = (int(grados)
                 + int(minutos) / 60
                 + float((segundos or "0").replace(",", ".")) / 3600)

        rumbo = rumbo.upper()
        if rumbo in ("S", "W", "O"):
            valor = -valor

        if rumbo in ("N", "S") and lat is None:
            lat = valor
        elif rumbo in ("E", "W", "O") and lng is None:
            lng = valor

    return _punto(lat, lng) if lat is not None and lng is not None else None


def _coordenadas_en(texto: str):
    """Los patrones conocidos, aplicados a una URL o al HTML de una página."""
    if not texto:
        return None

    plano = unquote(texto)

    for patron in PATRONES:
        for m in re.finditer(patron, plano, re.IGNORECASE):
            punto = _punto(m.group(1), m.group(2))
            if punto:
                return punto

    return _de_dms(plano)


def _de_google(url: str):
    punto = _coordenadas_en(url)
    if punto:
        return punto

    # Los mismos parámetros, pero leídos de verdad: así se aceptan los que
    # vienen con espacios o escapados de forma rara.
    qs = parse_qs(urlparse(url).query)
    for clave in ("q", "query", "ll", "center", "destination", "daddr", "sll"):
        for valor in qs.get(clave, []):
            punto = _par(unquote(valor)) or _de_dms(unquote(valor))
            if punto:
                return punto

    return None


def _de_ll(url: str):
    """Apple Maps y Waze: el punto va en ?ll= o en ?q=, y si no, en la URL."""
    qs = parse_qs(urlparse(url).query)
    for clave in ("ll", "q", "coordinate", "daddr", "latlng", "to"):
        for valor in qs.get(clave, []):
            valor = unquote(valor)
            # Waze escribe el destino como "ll.21.17,-98.59"
            punto = _par(valor.replace("ll.", "", 1))
            if punto:
                return punto

    return _coordenadas_en(url)


def _de_osm(url: str):
    p = urlparse(url)
    qs = parse_qs(p.query)

    if "mlat" in qs and "mlon" in qs:
        punto = _punto(qs["mlat"][0], qs["mlon"][0])
        if punto:
            return punto

    m = re.search(rf"map=\d+(?:\.\d+)?/({NUM})/({NUM})", p.fragment or p.query or "")
    return _punto(m.group(1), m.group(2)) if m else None


EXTRACTORES = {"google": _de_google, "apple": _de_ll, "waze": _de_ll, "osm": _de_osm}


# ── Salir a la red ────────────────────────────────────────────────────────────

def _seguible(url: str) -> bool:
    """
    Si se le puede hacer una petición a esa URL.

    El acortador manda a un dominio de Google y a veces pasa por una página de
    consentimiento antes de llegar al mapa. Esos saltos se siguen; cualquier
    otro host, no: un enlace pegado en el chat no debe convertirse en una
    petición a un sitio arbitrario desde el servidor del bot.
    """
    host = (urlparse(url).hostname or "").lower()

    return (host in ("maps.app.goo.gl", "goo.gl")
            or _es_dominio(host, "google.com")
            or _es_dominio(host, "google.com.mx"))


async def _resolver_corto(client: httpx.AsyncClient, url: str, max_saltos: int = 6):
    """
    Sigue la cadena de redirecciones de un enlace corto hasta el largo.

    Son varios saltos y no uno: Google manda primero a un dominio suyo y de ahí
    al mapa. Con un solo salto, la mitad de los enlaces se quedaban en el
    camino y el cliente recibía "no pude obtener la ubicación".
    """
    for _ in range(max_saltos):
        if _tipo_host(url) not in (None, "corto"):
            return url

        if not _seguible(url):
            return None

        try:
            r = await client.get(url, headers=CABECERAS, follow_redirects=False)
        except httpx.HTTPError:
            return None

        destino = r.headers.get("location")
        if not destino:
            # Ya no redirige: si aterrizó en un mapa, sirve igual
            return url if _tipo_host(url) else None

        url = urljoin(url, destino)

    return None


async def _de_html(client: httpx.AsyncClient, url: str):
    """
    Las coordenadas dentro de la página, cuando la URL no las trae.

    Pasa con algunos pines sueltos: la URL final solo lleva el identificador
    del sitio y el punto aparece en el HTML. Se lee nada más el principio y
    solo de un dominio de Google.
    """
    if not _seguible(url):
        return None

    try:
        async with client.stream("GET", url, headers=CABECERAS,
                                 follow_redirects=True) as r:
            if r.status_code >= 400:
                return None

            trozos, total = [], 0
            async for trozo in r.aiter_bytes():
                trozos.append(trozo)
                total += len(trozo)
                if total >= MAX_BYTES_HTML:
                    break
    except httpx.HTTPError:
        return None

    html = b"".join(trozos)[:MAX_BYTES_HTML].decode("utf-8", "ignore")

    return _coordenadas_en(html)


async def extraer_coordenadas(texto: str):
    """
    Devuelve:
        None                     -> el texto no trae enlaces (es una dirección escrita)
        {"estado": "ok", "lat": .., "lng": ..}
        {"estado": "sin_coords"} -> es un enlace de mapas, pero no se obtuvieron coordenadas
        {"estado": "no_mapa"}    -> hay enlaces, pero ninguno es de una app de mapas
    """
    enlaces = _encontrar_enlaces(texto)
    if not enlaces:
        return None

    hubo_mapa = False

    async with httpx.AsyncClient(timeout=8) as client:
        for enlace in enlaces:
            tipo = _tipo_host(enlace)
            if tipo is None:
                continue

            hubo_mapa = True

            if tipo == "corto":
                largo = await _resolver_corto(client, enlace)
                if not largo:
                    continue

                enlace = largo
                tipo = _tipo_host(enlace)
                if tipo in (None, "corto"):
                    continue

            punto = EXTRACTORES[tipo](enlace)

            # Último recurso, y solo para Google: abrir la página y buscar ahí
            if not punto and tipo == "google":
                punto = await _de_html(client, enlace)

            if punto:
                return {"estado": "ok", "lat": punto[0], "lng": punto[1]}

    return {"estado": "sin_coords" if hubo_mapa else "no_mapa"}

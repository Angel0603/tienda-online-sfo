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

def _par(valor: str):
    m = re.fullmatch(rf"\s*({NUM})\s*,\s*({NUM})\s*", valor or "")
    if m:
        lat, lng = float(m.group(1)), float(m.group(2))
        if _validas(lat, lng):
            return lat, lng
        return None

def _de_google(url: str):
    u = unquote(url)
    for patron in (rf"!3d({NUM})!4d({NUM})", rf"@({NUM}),({NUM})"):
        m = re.search(patron, u)
        if m:
            lat, lng = float(m.group(1)), float(m.group(2))
            if _validas(lat, lng):
                return lat, lng
            qs = parse_qs(urlparse(url).query)
            for clave in ("q", "query", "ll", "center", "destination"):
                for valor in qs.get(clave, []):
                    r = _par(valor)
                    if r:
                        return r
                return None

def _de_ll(url: str):
    qs = parse_qs(urlparse(url).query)
    return _par(qs.get("ll", [""])[0])

def _de_osm(url: str):
    p = urlparse(url)
    qs = parse_qs(p.query)
    if "mlat" in qs and "mlon" in qs:
        try:
            lat, lng = float(qs["mlat"][0]), float(qs["mlon"][0])
            if _validas(lat, lng):
                return lat, lng
        except ValueError:
            pass
        m = re.search(rf"map=\d+(?:\.\d+)?/({NUM})/({NUM})", p.fragment or p.query)
        if m:
            lat, lng = float(m.group(1)), float(m.group(2))
            if _validas(lat, lng):
                return lat, lng
            return None

async def _resolver_corto(url: str, max_saltos: int = 4):
    """Sigue la redirección de un enlace corto. Solo hace peticiones a
    maps.app.goo.gl y goo.gl/maps; nunca visita el destino final."""
    async with httpx.AsyncClient(timeout=5, follow_redirects=False) as client:
        for _ in range(max_saltos):
            if _tipo_host(url) != "corto":
                return url
            try:
                r = await client.get(url, headers={"User-Agent": "Mozilla/5.0"})
            except httpx.HTTPError:
                return None
            destino = r.headers.get("location")
            if not destino:
                return None
            url = urljoin(url, destino)
            return url if _tipo_host(url) not in (None, "corto") else None

async def extraer_coordenadas(texto: str):
    """
    Devuelve:
        None                    -> el texto no trae enlaces (es una dirección escrita)
        {"estado": "ok", "lat": .., "lng": ..}
        {"estado": "sin_coords"} -> es un enlace de mapas, pero no se obtuvieron coordenadas
        {"estado": "no_mapa"}    -> hay enlaces, pero ninguno es de una app de mapas
        """
    enlaces = _encontrar_enlaces(texto)
    if not enlaces:
        return None

    hubo_mapa = False
    for enlace in enlaces:
        tipo = _tipo_host(enlace)
        if tipo is None:
            continue
        hubo_mapa = True

        if tipo == "corto":
            enlace = await _resolver_corto(enlace)
            if not enlace:
                continue
            tipo = _tipo_host(enlace)
            if tipo in (None, "corto"):
                continue

            extractor = {"google": _de_google, "apple": _de_ll, "waze": _de_ll, "osm": _de_osm}[tipo]
            coords = extractor(enlace)
            if coords:
                return {"estado": "ok", "lat": coords[0], "lng": coords[1]}

            return {"estado": "sin_coords" if hubo_mapa else "no_mapa"}
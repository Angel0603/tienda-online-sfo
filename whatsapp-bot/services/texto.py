"""Limpieza y comprensión básica del texto de los clientes (sin modelos ni dependencias externas)."""
import re
import unicodedata
from datetime import date, datetime, timedelta, timezone
from difflib import SequenceMatcher

# Abreviaturas y formas de escribir comunes (ya sin acentos y en minúsculas)
ABREVIATURAS = {
    "xq": "porque", "xk": "porque", "pq": "porque", "pk": "porque", "porq": "porque",
    "porke": "porque", "porqe": "porque", "xke": "porque",
    "q": "que", "k": "que", "ke": "que", "qe": "que",
    "x": "por", "d": "de", "pa": "para", "xa": "para",
    "tmb": "tambien", "tb": "tambien", "tambn": "tambien", "tmbn": "tambien", "tamb": "tambien",
    "bn": "bien", "ntp": "no te preocupes",
    "simon": "si", "sip": "si", "sipi": "si", "sii": "si", "sis": "si",
    "nel": "no", "nop": "no", "nope": "no",
    "grax": "gracias", "grasias": "gracias", "gracs": "gracias", "grcs": "gracias", "thx": "gracias",
    "pls": "por favor", "porfa": "por favor", "porfis": "por favor", "xfa": "por favor",
    "xfavor": "por favor", "porfavor": "por favor",
    "cto": "cuanto", "dnd": "donde", "dnde": "donde",
    "aki": "aqui", "aqi": "aqui",
    "pos": "pues", "pus": "pues", "ps": "pues",
    "ola": "hola", "hla": "hola", "holi": "hola", "hol": "hola",
    "bnas": "buenas", "bns": "buenas",
}

PALABRAS_VACIAS = {
    "de", "del", "la", "el", "los", "las", "un", "una", "unos", "unas", "con", "sin", "para",
    "por", "que", "y", "o", "en", "a", "al", "me", "mi", "tu", "su", "se", "lo", "le", "es",
    "hay", "tienen", "tiene", "tienes", "precio", "precios", "costo", "cuanto", "cuesta", "vale",
    "quiero", "quisiera", "comprar", "agrega", "agregar", "ocupo", "necesito", "favor",
    "buenas", "buenos", "tardes", "dias", "noches", "hola", "si", "no", "pero", "como", "mas",
    "muy", "esta", "este", "estan", "cual", "cuales", "algun", "alguna", "tambien", "quiere",
}

# Palabras parecidas a otras que NO deben confundirse al comparar de forma aproximada
NO_APROXIMAR = {"cuando", "costa", "donde", "como"}


def quitar_acentos(texto: str) -> str:
    return "".join(c for c in unicodedata.normalize("NFD", texto) if unicodedata.category(c) != "Mn")


def limpiar(texto: str) -> str:
    """Minúsculas, sin acentos ni signos. No cambia las palabras (sirve para nombres de producto)."""
    t = quitar_acentos((texto or "").lower())
    t = re.sub(r"[^a-z0-9\s]", " ", t)
    return re.sub(r"\s+", " ", t).strip()


def normalizar(texto: str) -> str:
    """limpiar + letras repetidas (holaaa -> hola) + abreviaturas (xq -> porque)."""
    t = re.sub(r"([a-z])\1{2,}", r"\1", limpiar(texto))
    palabras = []
    for w in t.split():
        palabras.extend(ABREVIATURAS.get(w, w).split())
    return " ".join(palabras)


def tokens_de(texto: str) -> list:
    return normalizar(texto).split()


def similar(a: str, b: str) -> float:
    return SequenceMatcher(None, a, b).ratio()


def _parecida(token: str, palabra: str) -> bool:
    if token == palabra:
        return True
    if token in NO_APROXIMAR or len(palabra) < 5 or len(token) < 4:
        return False
    return abs(len(token) - len(palabra)) <= 2 and similar(token, palabra) >= 0.82


def coincide(tokens: list, palabras: list) -> bool:
    """True si alguna palabra aparece en los tokens (las largas toleran faltas de ortografía)."""
    return any(_parecida(t, p) for p in palabras for t in tokens)


def buscar_producto(mensaje: str, productos: list):
    """Producto cuyo nombre comparte más palabras con el mensaje (tolera faltas: bosina -> bocina)."""
    msg = [t for t in tokens_de(mensaje) if (len(t) >= 3 or t.isdigit()) and t not in PALABRAS_VACIAS]
    if not msg:
        return None
    mejor, mejor_n = None, 0
    for p in productos:
        if not isinstance(p, dict):
            continue
        nombre = {w for w in limpiar(p.get("nombre", "")).split()
                  if (len(w) >= 3 or w.isdigit()) and w not in PALABRAS_VACIAS}
        n = sum(1 for w in nombre if any(_parecida(t, w) for t in msg))
        if n > mejor_n:
            mejor, mejor_n = p, n
    return mejor


# ── Sí / No ──────────────────────────────────────────────
_SI_EXACTOS = {"si", "s", "yes", "claro", "correcto", "dale", "va", "sale", "ok", "okey", "oki",
               "vale", "afirmativo", "confirmo", "confirmado", "asi es", "de acuerdo", "esta bien",
               "todo bien", "todo correcto", "claro que si", "por supuesto", "orale"}
_SI_INICIO = {"si", "claro", "dale", "ok", "okey", "correcto", "confirmo", "confirmado",
              "afirmativo", "orale"}
_NO_EXACTOS = {"no", "n", "nada", "ninguno", "ninguna", "cancelar", "cancela", "cancelo", "no gracias"}


def es_si(texto: str) -> bool:
    t = tokens_de(texto)
    n = " ".join(t)
    if n in _SI_EXACTOS:
        return True
    return bool(t) and t[0] in _SI_INICIO and len(t) <= 4 and "no" not in t


def es_no(texto: str) -> bool:
    t = tokens_de(texto)
    n = " ".join(t)
    if n in _NO_EXACTOS:
        return True
    if not t or any(x.isdigit() for x in t):
        return False
    if len(t) > 1 and t[1] in {"se", "estoy", "seguro", "creo", "entiendo"}:
        return False  # "no sé", "no estoy seguro": duda, no una negativa
    return (t[0] == "no" and len(t) <= 5) or t[0] in {"cancelar", "cancela", "cancelo", "ninguno", "ninguna"}


# ── Números escritos con letra (opciones de entrega) ─────
_NUMEROS = {"uno": 1, "una": 1, "primero": 1, "primera": 1, "dos": 2, "segundo": 2, "segunda": 2,
            "tres": 3, "tercero": 3, "tercera": 3, "cuatro": 4, "cuarto": 4, "cinco": 5, "quinto": 5}


def numero_de_opcion(texto: str):
    """'2', 'la dos', 'opcion 3', 'tercera' -> int. Devuelve None si no hay uno solo claro."""
    encontrados = set()
    for t in tokens_de(texto):
        if t.isdigit() and len(t) <= 2:
            encontrados.add(int(t))
        elif t in _NUMEROS:
            encontrados.add(_NUMEROS[t])
    return encontrados.pop() if len(encontrados) == 1 else None


# ── Fechas ───────────────────────────────────────────────
_DIAS = {"lunes": 0, "martes": 1, "miercoles": 2, "jueves": 3, "viernes": 4, "sabado": 5, "domingo": 6}


def hoy_mx() -> date:
    """Fecha de hoy en Ciudad de México (UTC-6 fijo: México ya no usa horario de verano)."""
    return datetime.now(timezone(timedelta(hours=-6))).date()


def _crear(anio, mes, dia):
    try:
        return date(anio, mes, dia)
    except ValueError:
        return None


def parse_fecha(texto: str, hoy: date | None = None):
    """Acepta 2026-11-15, 15/11/2026, 15/11, hoy, mañana, pasado mañana, viernes, 'el 20'. Devuelve date o None."""
    hoy = hoy or hoy_mx()
    t = re.sub(r"\s+", " ", quitar_acentos((texto or "").lower())).strip()

    m = re.search(r"\b(\d{4})-(\d{1,2})-(\d{1,2})\b", t)
    if m:
        return _crear(int(m.group(1)), int(m.group(2)), int(m.group(3)))

    m = re.search(r"\b(\d{1,2})[/\-.](\d{1,2})[/\-.](\d{2,4})\b", t)
    if m:
        anio = int(m.group(3))
        anio = anio + 2000 if anio < 100 else anio
        return _crear(anio, int(m.group(2)), int(m.group(1)))

    m = re.search(r"\b(\d{1,2})[/\-.](\d{1,2})\b", t)
    if m:
        f = _crear(hoy.year, int(m.group(2)), int(m.group(1)))
        if f and f < hoy:
            f = _crear(hoy.year + 1, int(m.group(2)), int(m.group(1)))
        return f

    palabras = set(re.findall(r"[a-z]+", t))
    if "pasado" in palabras and "manana" in palabras:
        return hoy + timedelta(days=2)
    if "manana" in palabras:
        return hoy + timedelta(days=1)
    if "hoy" in palabras:
        return hoy
    for nombre, num in _DIAS.items():
        if nombre in palabras:
            falta = (num - hoy.weekday()) % 7 or 7
            return hoy + timedelta(days=falta)

    m = re.search(r"\b(?:dia|el)\s+(\d{1,2})\b", t)
    if m:
        f = _crear(hoy.year, hoy.month, int(m.group(1)))
        if f is None or f < hoy:
            mes = hoy.month + 1
            f = _crear(hoy.year + (mes > 12), 1 if mes > 12 else mes, int(m.group(1)))
        return f
    return None


# ── Buscar varios productos (por nombre y, si no hay, por categoría) ──
def _puntaje(mensaje_tokens: list, palabras: set) -> int:
    return sum(1 for w in palabras if any(_parecida(t, w) for t in mensaje_tokens))


def buscar_productos(mensaje: str, productos: list) -> list:
    """Productos que mejor coinciden con el mensaje, de más a menos parecido.

    Solo devuelve los de mayor coincidencia por nombre ("bocina tws" gana a "bocina").
    Si ninguno coincide por nombre, busca por nombre de categoría ("audífonos").
    """
    msg = [t for t in tokens_de(mensaje) if (len(t) >= 3 or t.isdigit()) and t not in PALABRAS_VACIAS]
    if not msg:
        return []
    validos = [p for p in productos if isinstance(p, dict)]

    def palabras(texto):
        return {w for w in limpiar(texto).split() if (len(w) >= 3 or w.isdigit()) and w not in PALABRAS_VACIAS}

    puntos = [(_puntaje(msg, palabras(p.get("nombre", ""))), p) for p in validos]
    mejor = max((n for n, _ in puntos), default=0)
    if mejor > 0:
        return [p for n, p in puntos if n == mejor]

    por_categoria = []
    for p in validos:
        cats = p.get("categorias") or []
        texto_cats = " ".join(c.get("nombre", "") for c in cats if isinstance(c, dict))
        if _puntaje(msg, palabras(texto_cats)) > 0:
            por_categoria.append(p)
    return por_categoria


# ── Cancelar un pedido en curso ──────────────────────────
_CANCELAR_VERBOS = {"cancelar", "cancela", "cancelo", "cancelalo", "cancelenlo", "cancelen", "cancelarlo"}
_CANCELAR_FRASES = {"salir", "olvidalo", "dejalo", "dejalo asi", "ya no quiero", "ya no lo quiero",
                    "no quiero continuar", "ya no quiero continuar", "no quiero seguir",
                    "ya no quiero seguir", "mejor ya no"}


def es_cancelar(texto: str) -> bool:
    """'cancelar', 'quiero cancelar mi pedido', 'ya no quiero'... Un simple 'no' NO cancela."""
    t = tokens_de(texto)
    if not t:
        return False
    if " ".join(t) in _CANCELAR_FRASES:
        return True
    return len(t) <= 6 and any(w in _CANCELAR_VERBOS for w in t)


# ── Direcciones: rechazar texto sin sentido ("sdcvsfvgbfgbnfgb") ──
_FILAS_TECLADO = ("qwertyuiop", "asdfghjkl", "zxcvbnm")
_ABREV_DIRECCION = {"av", "avda", "blvd", "bvd", "cd", "col", "fracc", "km", "mz", "mza", "lt", "ctra",
                    "calz", "sn", "esq", "pte", "cda", "priv", "prol", "edo", "mpio", "int", "ext", "no"}
_NO_ES_DIRECCION = {"hola", "gracias", "ok", "okey", "si", "no", "se", "buenas", "buenos", "tardes",
                    "dias", "noches", "bien", "adios", "hey", "nada", "ya", "listo", "claro",
                    "que", "porque", "pues", "x", "xd", "jaja", "jeje"}


def _teclado(w: str) -> bool:
    for fila in _FILAS_TECLADO:
        for i in range(len(fila) - 3):
            seg = fila[i:i + 4]
            if seg in w or seg[::-1] in w:
                return True
    return False


def _palabra_rara(w: str) -> bool:
    """True si la palabra parece teclazo al azar y no una palabra en español."""
    if len(w) > 20:
        return True
    if re.fullmatch(r"(ja|je|ji|jo|ha|he|hi)+", w) and len(w) >= 4:
        return True
    if re.search(r"[bcdfghjklmnpqrstvwxyz]{5,}", w):   # 5 consonantes seguidas
        return True
    if re.search(r"(.)\1{3,}", w):                       # aaaa
        return True
    if _teclado(w):                                      # asdf, qwer...
        return True
    vocales = sum(1 for c in w if c in "aeiou")
    if len(w) >= 6 and vocales / len(w) < 0.15:
        return True
    if len(w) >= 2 and vocales == 0 and w not in _ABREV_DIRECCION:
        return True
    return False


def direccion_valida(texto: str) -> bool:
    """Revisa que el texto parezca una dirección: sin diccionario, solo reglas sencillas."""
    t = limpiar(texto)
    tokens = t.split()
    if len(t) < 5 or not tokens or not any(c.isalpha() for c in t):
        return False
    if all(w in _NO_ES_DIRECCION for w in tokens):
        return False
    raras = sum(1 for w in tokens if w.isalpha() and _palabra_rara(w))
    if len(tokens) <= 3:
        return raras == 0
    return raras * 2 < len(tokens)


def _tokens_con_sentido(tokens: list) -> bool:
    raras = sum(1 for w in tokens if w.isalpha() and _palabra_rara(w))
    if len(tokens) <= 3:
        return raras == 0
    return raras * 2 < len(tokens)


def nombre_con_sentido(texto: str) -> bool:
    """Un nombre de persona: solo letras, sin teclazos ("sdcvsf"), sin saludos."""
    t = limpiar(texto)
    tokens = t.split()
    if not tokens or len(tokens) > 5 or any(c.isdigit() for c in t):
        return False
    if sum(c.isalpha() for c in t) < 2 or all(w in _NO_ES_DIRECCION for w in tokens):
        return False
    return not any(_palabra_rara(w) for w in tokens)


def referencia_valida(texto: str) -> bool:
    """Referencia del domicilio ('casa azul'). 'No' o 'ninguna' también valen: es opcional."""
    t = limpiar(texto)
    tokens = t.split()
    if not tokens:
        return False
    if es_no(texto):
        return True
    if all(w in _NO_ES_DIRECCION for w in tokens) or not any(c.isalpha() for c in t):
        return False
    return _tokens_con_sentido(tokens)


_PREFIJO_NOMBRE = re.compile(
    r"^\s*(?:hola|buenas|buenos dias|buenas tardes|buenas noches)?[,.!\s]*"
    r"(?:me llamo|mi nombre es|mi nombre|yo soy|soy|es)\s+", re.IGNORECASE)


def quitar_prefijo_nombre(texto: str) -> str:
    """'me llamo Juan' / 'soy Ana' -> 'Juan' / 'Ana'."""
    return _PREFIJO_NOMBRE.sub("", texto or "", count=1).strip()


# ── Teléfonos de México ──────────────────────────────────
_PREFIJOS_TEL = ("521", "52", "045", "044", "01")   # +52 1, +52, 045, 044, 01 (marcación antigua)


def normalizar_telefono_mx(texto: str):
    """Devuelve el teléfono con 10 dígitos o None si no es un número mexicano válido.

    Acepta: 7713411218, 771 341 1218, (771) 341-1218, 771.341.1218, +52 771 341 1218,
    52 771 341 1218, +52 1 771 341 1218, 044 771 341 1218, 01 771 341 1218.
    """
    digitos = re.sub(r"\D", "", texto or "")
    for prefijo in _PREFIJOS_TEL:
        if digitos.startswith(prefijo) and len(digitos) == len(prefijo) + 10:
            digitos = digitos[len(prefijo):]
            break
    if len(digitos) != 10 or digitos[0] not in "23456789" or len(set(digitos)) < 3:
        return None
    return digitos


def formato_telefono(digitos: str) -> str:
    """7713411218 -> 771 341 1218"""
    return f"{digitos[:3]} {digitos[3:6]} {digitos[6:]}" if len(digitos) == 10 else digitos

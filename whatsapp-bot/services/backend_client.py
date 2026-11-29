"""Llamadas al backend .NET."""

import httpx

import config

_CABECERA_BOT = {"X-Bot-Key": config.BOT_API_KEY}


async def get_productos(vendedor_id: str | None = None):
    """
    Trae TODOS los productos disponibles (el backend pagina de 20 en 20 por defecto).
    Con vendedor_id solo trae los de ese vendedor: en el chat de un vendedor el bot
    no debe cotizar productos de otro.
    """
    productos = []
    pagina = 1
    params_base = {"porPagina": 100}
    if vendedor_id:
        params_base["vendedorId"] = vendedor_id

    async with httpx.AsyncClient(timeout=15) as client:
        while True:
            try:
                response = await client.get(
                    f"{config.BACKEND_URL}/api/productos",
                    params={**params_base, "pagina": pagina},
                )
            except httpx.HTTPError as e:
                print(f"ERROR get_productos: {e}")
                break

            if response.status_code != 200:
                print(f"ERROR get_productos: {response.status_code} {response.text[:200]}")
                break

            data = response.json()
            if isinstance(data, list):  # por si algún día deja de paginar
                return data

            productos.extend(data.get("datos", []))
            if pagina >= data.get("totalPaginas", 1):
                break
            pagina += 1

    return productos


async def get_producto(producto_id: str):
    async with httpx.AsyncClient(timeout=15) as client:
        response = await client.get(f"{config.BACKEND_URL}/api/productos/{producto_id}")
        if response.status_code != 200:
            return None
        return response.json()


async def get_opciones_entrega(vendedor_id: str | None = None):
    """
    Opciones de entrega. Cada vendedor tiene las suyas: entrega a domicilio y
    puntos de recogida son distintos para cada negocio.
    """
    params = {"vendedorId": vendedor_id} if vendedor_id else None
    async with httpx.AsyncClient(timeout=15) as client:
        try:
            response = await client.get(
                f"{config.BACKEND_URL}/api/opcionesEntrega", params=params
            )
        except httpx.HTTPError as e:
            print(f"ERROR get_opciones_entrega: {e}")
            return []

        if response.status_code != 200:
            print(f"ERROR get_opciones_entrega: {response.status_code} {response.text[:200]}")
            return []
        return response.json()


async def crear_pedido(datos: dict):
    # El backend solo acepta pedidos que traigan la clave compartida del bot (BOT_API_KEY)
    async with httpx.AsyncClient(timeout=20) as client:
        response = await client.post(
            f"{config.BACKEND_URL}/api/pedidos",
            json=datos,
            headers=_CABECERA_BOT,
        )
        response.raise_for_status()  # si el backend lo rechaza, el bot avisa que hubo un problema
        return response.json()


async def get_carrito_de_vendedor(codigo: str, vendedor_id: str):
    """
    La parte del carrito que le toca a ESTE vendedor.

    El carrito de la web puede traer productos de varios vendedores. El backend
    agrupa por el vendedor de cada producto y aquí se pide solo un grupo, el del
    vendedor cuyo chat recibió el mensaje. Los demás grupos vienen resumidos en
    otrosVendedores, para poder decirle al cliente dónde pedir lo que falta.

    Devuelve None si el código no existe, ya expiró o no tiene nada de este vendedor.
    """
    url = f"{config.BACKEND_URL}/api/carritoTemporal/{codigo}/vendedor/{vendedor_id}"
    async with httpx.AsyncClient(timeout=15) as client:
        try:
            response = await client.get(url, headers=_CABECERA_BOT)
        except httpx.HTTPError as e:
            print(f"ERROR get_carrito_de_vendedor: {e}")
            return None

        if response.status_code == 200:
            return response.json()
        if response.status_code != 404:
            print(f"ERROR get_carrito_de_vendedor: "
                  f"{response.status_code} {response.text[:200]}")
        return None


async def get_ultima_entrega(telefono: str, vendedor_id: str | None):
    """
    Lo que este cliente ya le dio a este vendedor en pedidos anteriores.

    Devuelve {"direccion", "referencia", "numero_alterno"} —cualquiera puede
    venir vacío— o None si no hay nada. Un fallo aquí no debe romper el pedido:
    si el backend no contesta, el bot pregunta todo como siempre.
    """
    if not vendedor_id:
        return None

    url = f"{config.BACKEND_URL}/api/pedidos/ultima-entrega"
    async with httpx.AsyncClient(timeout=10) as client:
        try:
            response = await client.get(
                url,
                params={"telefono": telefono, "vendedorId": vendedor_id},
                headers=_CABECERA_BOT,
            )
        except httpx.HTTPError as e:
            print(f"ERROR get_ultima_entrega: {e}")
            return None

        if response.status_code != 200:
            print(f"ERROR get_ultima_entrega: {response.status_code} {response.text[:200]}")
            return None

        datos = response.json() or {}
        if not datos.get("direccion") and not datos.get("numeroAlterno"):
            return None

        return {
            "direccion": datos.get("direccion") or "",
            "referencia": datos.get("referencia") or "",
            "numero_alterno": datos.get("numeroAlterno") or "",
            "lat": datos.get("latitud"),
            "lng": datos.get("longitud"),
        }


async def marcar_carrito_usado(codigo: str, vendedor_id: str):
    """
    Marca como usado solo el grupo de este vendedor. Los grupos de los demás
    siguen disponibles: el cliente todavía tiene que pedirles a ellos con el
    mismo código.
    """
    url = f"{config.BACKEND_URL}/api/carritoTemporal/{codigo}/usar/{vendedor_id}"
    async with httpx.AsyncClient(timeout=15) as client:
        try:
            await client.patch(url, headers=_CABECERA_BOT)
        except httpx.HTTPError as e:
            print(f"ERROR marcar_carrito_usado ({codigo}): {e}")


async def get_bloqueados(vendedor_id: str | None) -> list[str] | None:
    """
    Los números que este vendedor dejó de atender.

    Devuelve None cuando no se pudo preguntar, que es distinto de una lista
    vacía: ante la duda el bot atiende. Dejar de contestarle a todo el mundo
    porque el backend no responde sería mucho peor que atender una vez a
    alguien bloqueado.
    """
    if not vendedor_id:
        return None

    url = f"{config.BACKEND_URL}/api/pedidos/bloqueados/{vendedor_id}"
    async with httpx.AsyncClient(timeout=10) as client:
        try:
            response = await client.get(url, headers=_CABECERA_BOT)
        except httpx.HTTPError as e:
            print(f"ERROR get_bloqueados: {e}")
            return None

        if response.status_code != 200:
            print(f"ERROR get_bloqueados: {response.status_code} {response.text[:200]}")
            return None

        try:
            return [str(t) for t in (response.json() or [])]
        except ValueError:
            return None

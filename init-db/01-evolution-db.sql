-- Base de datos de Evolution API.
--
-- Evolution guarda ahí sus instancias, contactos y mensajes. Va separada de
-- tienda_db a propósito: son dos sistemas distintos y Evolution administra su
-- propio esquema con sus migraciones. Mezclarlas haría que una actualización
-- de Evolution tocara tablas en la misma base que tus pedidos.
--
-- Esto corre una sola vez, cuando el volumen de Postgres está vacío. Si la
-- base ya existe, Postgres no vuelve a ejecutar esta carpeta.

CREATE DATABASE evolution_db;

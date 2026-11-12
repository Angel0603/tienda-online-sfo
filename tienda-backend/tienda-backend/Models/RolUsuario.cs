namespace tienda_backend.Models
{
    /// <summary>
    /// Rol de la cuenta. Admin incluye todo lo de Vendedor: el administrador
    /// también vende, así que sigue teniendo sus productos y sus pedidos.
    /// </summary>
    public enum RolUsuario
    {
        Vendedor,
        Admin
    }
}

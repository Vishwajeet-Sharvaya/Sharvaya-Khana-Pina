namespace SharvayaPetPooja.Helpers
{
    /// <summary>
    /// Immutable multi-tenant scoping context carrying Company, Location (Outlet), and Financial Year.
    /// </summary>
    public sealed record TenantContext(int CompanyId, int OutletId, string FinYear);
}

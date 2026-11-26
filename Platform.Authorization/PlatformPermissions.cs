namespace Platform.Authorization;

public static class PlatformPermissions
{
    public const string EnrollmentsRead = "enrollments:read";
    public const string EnrollmentsCreate = "enrollments:create";
    public const string EnrollmentsUpdate = "enrollments:update";
    public const string EnrollmentsDelete = "enrollments:delete";
    public const string EnrollmentsApprove = "enrollments:approve";

    public const string CatalogRead = "catalog:read";
    public const string CatalogCreate = "catalog:create";
    public const string CatalogUpdate = "catalog:update";
    public const string CatalogDelete = "catalog:delete";
    public const string CatalogPublish = "catalog:publish";

    public const string PaymentsRead = "payments:read";
    public const string PaymentsProcess = "payments:process";
    public const string PaymentsRefund = "payments:refund";

    public const string ReviewsRead = "reviews:read";
}

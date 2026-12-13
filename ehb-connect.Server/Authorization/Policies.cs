namespace ehb_connect.Server.Authorization
{
    /// <summary>Names of the authorization policies, for <c>[Authorize(Policy = ...)]</c>.</summary>
    public static class Policies
    {
        /// <summary>
        /// Admins only (ASVS 8.2.1, R05). The role is checked in the database on every request,
        /// see <see cref="AdminRequirementHandler"/>.
        /// </summary>
        public const string Admin = "Admin";
    }

    /// <summary>The values of <see cref="Models.User.Role"/>.</summary>
    public static class Roles
    {
        public const string Admin = "Admin";
        public const string Student = "Student";
    }
}

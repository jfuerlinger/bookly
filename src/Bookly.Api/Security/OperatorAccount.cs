using Bookly.Contracts;
using Bookly.Core.UseCases;

namespace Bookly.Api.Security;

/// <summary>The user who runs this Bookly: owns the books from before there were users, and handles reports.</summary>
internal static class OperatorAccount
{
    public static string? GetEmail(IConfiguration configuration, IHostEnvironment environment)
    {
        var configured = configuration["Users:FirstOwner"];
        return UserEmail.Normalize(
            string.IsNullOrWhiteSpace(configured) && environment.IsDevelopment() ? UserHeader.DevelopmentUser : configured);
    }
}

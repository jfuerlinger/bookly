using System.Security.Claims;
using Bookly.Ui.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace Bookly.Ui.Tests;

internal static class TestVisitor
{
    public static Visitor Create(string? email = "reader@example.com", string environment = "Production")
    {
        var claims = email is null ? [] : new[] { new Claim(CloudflareAccess.EmailClaim, email) };
        var context = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test")) };
        return new Visitor(new HttpContextAccessor { HttpContext = context }, new TestEnvironment(environment));
    }

    private sealed class TestEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "Bookly.Ui";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}

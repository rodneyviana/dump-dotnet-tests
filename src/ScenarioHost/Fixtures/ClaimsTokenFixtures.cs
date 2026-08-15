using System.Security.Claims;

namespace ScenarioHost.Fixtures;

/// <summary>Builds ClaimsPrincipal/ClaimsIdentity graphs as the modern analog to the WIF SessionSecurityToken shown in !wtoken.</summary>
public sealed class ClaimsTokenFixtures
{
    public List<ClaimsPrincipal> RootedPrincipals { get; } = new();

    public ClaimsTokenFixtures()
    {
        RootedPrincipals.Add(BuildPrincipal("contoso\\administrator", "Administrators"));
        RootedPrincipals.Add(BuildPrincipal("contoso\\rviana", "Users"));
    }

    public static ClaimsPrincipal BuildPrincipal(string upn, string role)
    {
        var identity = new ClaimsIdentity(authenticationType: "ScenarioHost.Cookies");
        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, upn));
        identity.AddClaim(new Claim(ClaimTypes.Upn, upn + "@contoso.com"));
        identity.AddClaim(new Claim(ClaimTypes.Name, upn));
        identity.AddClaim(new Claim(ClaimTypes.Role, role));
        identity.AddClaim(new Claim("https://dump-dotnet-tests.local/claims/sessionid", Guid.NewGuid().ToString()));
        return new ClaimsPrincipal(identity);
    }
}

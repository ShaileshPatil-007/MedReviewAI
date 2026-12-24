using Azure.Core;
using Azure.Identity;

namespace Shared.Core.Security;

/// <summary>The only place in the solution that decides how a service signs in to Azure.</summary>
public static class AzureCredentialFactory
{
    /// <param name="isDevelopment">True on your laptop, false in Azure.</param>
    /// <param name="managedIdentityClientId">
    /// Client ID of the user-assigned identity. Leave empty for a system-assigned identity.
    /// </param>
    public static TokenCredential Create(bool isDevelopment, string? managedIdentityClientId)
    {
        if (isDevelopment)
        {
            // Uses your Visual Studio, VS Code, or "az login" session. Managed identity does not
            // exist on a laptop, and probing for it only adds a delay before the first call.
            return new DefaultAzureCredential(new DefaultAzureCredentialOptions
            {
                ExcludeManagedIdentityCredential = true,
                ExcludeWorkloadIdentityCredential = true
            });
        }

        // In Azure, use exactly one credential. A chain could silently pick an unexpected identity.
        var identity = string.IsNullOrWhiteSpace(managedIdentityClientId)
            ? ManagedIdentityId.SystemAssigned
            : ManagedIdentityId.FromUserAssignedClientId(managedIdentityClientId);

        return new ManagedIdentityCredential(identity);
    }
}
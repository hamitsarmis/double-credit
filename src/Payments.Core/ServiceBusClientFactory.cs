using Azure.Identity;
using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Configuration;

namespace Payments.Core;

public static class ServiceBusClientFactory
{
    /// <summary>
    /// Two ways in, chosen by configuration:
    ///
    /// ServiceBus:FullyQualifiedNamespace set (Azure): no secret at all. DefaultAzureCredential
    /// tries a list of sources in order; in an AKS pod with workload identity it finds the
    /// AZURE_CLIENT_ID / AZURE_TENANT_ID / AZURE_FEDERATED_TOKEN_FILE variables that the
    /// cluster injected, and trades the pod's Kubernetes token for an Entra ID token.
    ///
    /// Otherwise ConnectionStrings:ServiceBus (the local emulator, which has no Entra ID).
    /// </summary>
    public static ServiceBusClient Create(IConfiguration configuration)
    {
        var fullyQualifiedNamespace = configuration["ServiceBus:FullyQualifiedNamespace"];
        if (!string.IsNullOrWhiteSpace(fullyQualifiedNamespace))
            return new ServiceBusClient(fullyQualifiedNamespace, new DefaultAzureCredential());

        return new ServiceBusClient(
            configuration.GetConnectionString("ServiceBus")
                ?? throw new InvalidOperationException(
                    "Set ServiceBus:FullyQualifiedNamespace (passwordless) or ConnectionStrings:ServiceBus (emulator)."));
    }
}

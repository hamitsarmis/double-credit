# Workload identity, the Azure side. One user-assigned managed identity that the three
# Kubernetes service accounts are allowed to "become".

resource "azurerm_user_assigned_identity" "workloads" {
  name                = "id-${var.name}-workloads"
  location            = azurerm_resource_group.this.location
  resource_group_name = azurerm_resource_group.this.name

  depends_on = [azurerm_consumption_budget_resource_group.this]
}

# The trust. Each federated credential says: "a token issued by THIS cluster (issuer), for
# THIS service account (subject), may be exchanged for a token of this managed identity".
# No secret is stored anywhere; the pod proves who it is with a token the cluster signed.
resource "azurerm_federated_identity_credential" "service_account" {
  for_each = toset(["api", "ledger", "producer"])

  name                      = "fc-${each.key}"
  user_assigned_identity_id = azurerm_user_assigned_identity.workloads.id
  issuer                    = azurerm_kubernetes_cluster.this.oidc_issuer_url
  subject                   = "system:serviceaccount:${var.kubernetes_namespace}:${each.key}"
  audience                  = ["api://AzureADTokenExchange"]
}

# What the identity may do: send to and receive from this namespace's queues. Data roles,
# not management roles: it cannot create or delete queues.
resource "azurerm_role_assignment" "servicebus_sender" {
  scope                            = azurerm_servicebus_namespace.this.id
  role_definition_name             = "Azure Service Bus Data Sender"
  principal_id                     = azurerm_user_assigned_identity.workloads.principal_id
  principal_type                   = "ServicePrincipal"
  skip_service_principal_aad_check = true
}

resource "azurerm_role_assignment" "servicebus_receiver" {
  scope                            = azurerm_servicebus_namespace.this.id
  role_definition_name             = "Azure Service Bus Data Receiver"
  principal_id                     = azurerm_user_assigned_identity.workloads.principal_id
  principal_type                   = "ServicePrincipal"
  skip_service_principal_aad_check = true
}

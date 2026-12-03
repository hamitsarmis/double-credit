# Basic is the cheapest registry tier. It has a fixed daily charge whether used or not.
resource "azurerm_container_registry" "this" {
  name                = "acr${local.unique_name}"
  location            = azurerm_resource_group.this.location
  resource_group_name = azurerm_resource_group.this.name
  sku                 = "Basic"
  admin_enabled       = false # no username/password; pulls and pushes use Entra identities

  depends_on = [azurerm_consumption_budget_resource_group.this]
}

# "Attaching" the registry to the cluster is just this: the identity the nodes use to pull
# images (the kubelet identity) gets the AcrPull role on the registry.
resource "azurerm_role_assignment" "aks_pulls_from_acr" {
  scope                            = azurerm_container_registry.this.id
  role_definition_name             = "AcrPull"
  principal_id                     = azurerm_kubernetes_cluster.this.kubelet_identity[0].object_id
  principal_type                   = "ServicePrincipal"
  skip_service_principal_aad_check = true
}

# Basic tier: queues only, billed per operation, no fixed monthly charge.
resource "azurerm_servicebus_namespace" "this" {
  name                = "sb-${local.unique_name}"
  location            = azurerm_resource_group.this.location
  resource_group_name = azurerm_resource_group.this.name
  sku                 = "Basic"

  # Connection strings with keys (SAS) are switched OFF. The only way in is an Entra identity
  # with a data role, which makes "passwordless" a property of the namespace, not a promise.
  local_auth_enabled = false

  depends_on = [azurerm_consumption_budget_resource_group.this]
}

# Same settings as the emulator's Config.json.
resource "azurerm_servicebus_queue" "payments" {
  name               = "payments"
  namespace_id       = azurerm_servicebus_namespace.this.id
  lock_duration      = "PT10S"
  max_delivery_count = 10
}

# `make aks-config` reads these and writes the git-ignored files the aks overlay needs.

output "resource_group" {
  value = azurerm_resource_group.this.name
}

output "aks_name" {
  value = azurerm_kubernetes_cluster.this.name
}

output "acr_name" {
  value = azurerm_container_registry.this.name
}

output "acr_login_server" {
  value = azurerm_container_registry.this.login_server
}

output "servicebus_namespace" {
  value = azurerm_servicebus_namespace.this.name
}

output "servicebus_fqdn" {
  value = "${azurerm_servicebus_namespace.this.name}.servicebus.windows.net"
}

output "workload_identity_client_id" {
  description = "Not a secret: it names the identity, it does not prove anything."
  value       = azurerm_user_assigned_identity.workloads.client_id
}

output "sql_connection_string" {
  sensitive = true
  value     = "Server=tcp:${azurerm_mssql_server.this.fully_qualified_domain_name},1433;Database=ledger;User Id=${azurerm_mssql_server.this.administrator_login};Password=${random_password.sql_admin.result};Encrypt=True;TrustServerCertificate=False;Connection Timeout=60"
}

output "application_insights_connection_string" {
  sensitive = true
  value     = azurerm_application_insights.this.connection_string
}

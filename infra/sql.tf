# SQL authentication with a generated password, delivered to the pods as a Kubernetes Secret.
# (Entra authentication for SQL is a stretch goal.) The password is in the Terraform state.
resource "random_password" "sql_admin" {
  length           = 32
  special          = true
  override_special = "-_~." # nothing that needs escaping in a connection string
}

resource "azurerm_mssql_server" "this" {
  name = "sql-${local.unique_name}"
  # Azure SQL may be closed to new customers in a region where everything else is open
  # ("RequestDisallowedByAzure ... not accepting new customers"), so it can live elsewhere.
  location                     = coalesce(var.sql_location, var.location)
  resource_group_name          = azurerm_resource_group.this.name
  version                      = "12.0"
  administrator_login          = "ledgeradmin"
  administrator_login_password = random_password.sql_admin.result
  minimum_tls_version          = "1.2"

  depends_on = [azurerm_consumption_budget_resource_group.this]
}

# The special 0.0.0.0 rule means "allow connections from inside Azure", which includes the
# AKS node. It is every Azure customer, not just us: acceptable for a demo behind a strong
# password, not for production (that would be a private endpoint).
resource "azurerm_mssql_firewall_rule" "allow_azure_services" {
  name             = "AllowAzureServices"
  server_id        = azurerm_mssql_server.this.id
  start_ip_address = "0.0.0.0"
  end_ip_address   = "0.0.0.0"
}

# Serverless General Purpose database under the Azure SQL free offer: 100,000 vCore-seconds
# and 32 GB per month at no charge, up to 10 such databases per subscription.
# freeLimitExhaustionBehavior = AutoPause: when the free allowance runs out the database
# pauses until next month instead of starting to bill.
# azurerm has no argument for the free offer, so this one resource uses the raw ARM API,
# as shown on https://learn.microsoft.com/azure/azure-sql/database/free-offer
resource "azapi_resource" "ledger_database" {
  type      = "Microsoft.Sql/servers/databases@2023-08-01"
  name      = "ledger"
  parent_id = azurerm_mssql_server.this.id
  location  = azurerm_mssql_server.this.location

  body = {
    sku = {
      name     = "GP_S_Gen5"
      tier     = "GeneralPurpose"
      family   = "Gen5"
      capacity = 2
    }
    properties = {
      createMode                       = "Default"
      maxSizeBytes                     = 34359738368
      requestedBackupStorageRedundancy = "Local"
      useFreeLimit                     = true
      freeLimitExhaustionBehavior      = "AutoPause"
      autoPauseDelay                   = 60 # minutes idle before it pauses
    }
  }
}

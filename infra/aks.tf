resource "azurerm_kubernetes_cluster" "this" {
  name                = "aks-${var.name}"
  location            = azurerm_resource_group.this.location
  resource_group_name = azurerm_resource_group.this.name
  dns_prefix          = var.name

  # Free tier: no charge for the control plane, no SLA. We pay for the node VM and its disk.
  sku_tier = "Free"

  default_node_pool {
    name            = "system"
    node_count      = 1
    vm_size         = var.node_vm_size
    os_disk_size_gb = 32

    # Azure applies this default itself. Stating it keeps `terraform plan` quiet;
    # without it every plan would propose to remove the setting.
    upgrade_settings {
      max_surge = "10%"
    }
  }

  # We size the node pool ourselves; no automatic node provisioning.
  node_provisioning_profile {
    mode = "Manual"
  }

  # The cluster's own identity, used by AKS to manage load balancers, disks and so on.
  identity {
    type = "SystemAssigned"
  }

  # Workload identity, part 1: the cluster publishes an OIDC issuer URL. Entra ID can fetch
  # the cluster's public keys from it and so verify tokens that the cluster signs.
  oidc_issuer_enabled = true
  # Part 2: a webhook in the cluster that injects the token file and the AZURE_* environment
  # variables into pods labelled azure.workload.identity/use=true.
  workload_identity_enabled = true

  depends_on = [azurerm_consumption_budget_resource_group.this]
}

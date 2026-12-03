# Versions checked against the Terraform registry on 2026-12-03.
# "~> 5.15" allows 5.x releases from 5.15 up, never 6.0.
terraform {
  required_version = ">= 1.9"

  required_providers {
    azurerm = {
      source  = "hashicorp/azurerm"
      version = "~> 5.15"
    }
    # Only for the SQL database: azurerm cannot set the "free offer" flag, the raw ARM API can.
    azapi = {
      source  = "Azure/azapi"
      version = "~> 2.14"
    }
    random = {
      source  = "hashicorp/random"
      version = "~> 3.9"
    }
  }

  # State is kept in a local file (git-ignored). It contains the generated SQL password in
  # plain text, so treat terraform.tfstate like a secret.
}

provider "azurerm" {
  features {
    resource_group {
      # `terraform destroy` deletes the resource group even if it still holds something
      # Terraform does not know about (for example the leftover of a failed creation).
      # For this project that is the point: after `make down`, nothing is left.
      prevent_deletion_if_contains_resources = false
    }
  }
  subscription_id = var.subscription_id

  # Since azurerm 5 nothing is registered automatically. These are the Azure resource
  # providers (API families) this project uses; registering one is free.
  resource_providers_to_register = [
    "Microsoft.Consumption",
    "Microsoft.ContainerRegistry",
    "Microsoft.ContainerService",
    "Microsoft.Compute",
    "Microsoft.Insights",
    "Microsoft.ManagedIdentity",
    "Microsoft.Network",
    "Microsoft.OperationalInsights",
    "Microsoft.ServiceBus",
    "Microsoft.Sql",
    "Microsoft.Storage",
  ]
}

provider "azapi" {
  subscription_id = var.subscription_id
}

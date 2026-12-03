# Values go in terraform.tfvars (git-ignored). See example.tfvars.

variable "subscription_id" {
  type        = string
  description = "Azure subscription to deploy into. Never commit it."
}

variable "location" {
  type        = string
  description = "Azure region, for example westeurope."
}

variable "budget_alert_email" {
  type        = string
  description = "Address that receives the budget alerts."
}

variable "monthly_budget" {
  type        = number
  description = "Monthly budget for the resource group, in the subscription's billing currency."
}

variable "name" {
  type        = string
  default     = "doublecredit"
  description = "Base name for the resources. Lower-case letters and digits only."

  validation {
    condition     = can(regex("^[a-z0-9]{3,16}$", var.name))
    error_message = "Use 3-16 lower-case letters or digits."
  }
}

variable "node_vm_size" {
  type        = string
  default     = "Standard_B2als_v2"
  description = "VM size of the single AKS node. AKS needs at least 2 vCPU and 4 GB for a system pool."
}

variable "kubernetes_namespace" {
  type        = string
  default     = "double-credit"
  description = "Namespace of the workloads. Part of the federated credential's subject."
}

variable "sql_location" {
  type        = string
  default     = null
  description = "Region for Azure SQL only. Some regions refuse new SQL customers; set this to one that accepts them. Defaults to var.location."
}

# Everything lives in one resource group, so "is it gone?" is one question:
# does the resource group still exist?

resource "random_string" "suffix" {
  length  = 5
  upper   = false
  special = false
}

locals {
  # Registry, Service Bus and SQL server names are global across Azure, hence the suffix.
  unique_name = "${var.name}${random_string.suffix.result}"
}

resource "azurerm_resource_group" "this" {
  name     = "rg-${var.name}"
  location = var.location
}

# The budget exists before anything that costs money: every other resource depends on it.
# A budget does not stop spending. It sends email. Stopping is `make down`.
resource "azurerm_consumption_budget_resource_group" "this" {
  name              = "budget-${var.name}"
  resource_group_id = azurerm_resource_group.this.id
  amount            = var.monthly_budget
  time_grain        = "Monthly"

  time_period {
    # Must be the first day of a month. Fixed at creation; later runs must not move it.
    start_date = formatdate("YYYY-MM-01'T'00:00:00Z", timestamp())
  }

  notification {
    enabled        = true
    threshold      = 50
    operator       = "GreaterThan"
    threshold_type = "Actual"
    contact_emails = [var.budget_alert_email]
  }

  notification {
    enabled        = true
    threshold      = 90
    operator       = "GreaterThan"
    threshold_type = "Actual"
    contact_emails = [var.budget_alert_email]
  }

  notification {
    enabled        = true
    threshold      = 100
    operator       = "GreaterThan"
    threshold_type = "Forecasted"
    contact_emails = [var.budget_alert_email]
  }

  lifecycle {
    ignore_changes = [time_period]
  }
}

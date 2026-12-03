# double-credit

An idempotent payment consumer on Azure Kubernetes Service: one payment, two credits, and the fix.

> **Status: phase 2 of 4.** The system runs on Docker Compose and on a local Kubernetes (kind)
> cluster, and all five experiments give the expected result there
> ([raw output](experiments/results/kind.md)). Azure is next. Sections marked _TODO_ are filled in from real output as the phases complete.

## The bug

_TODO (written last): one paragraph, in plain words._

## Architecture

_TODO: Mermaid diagram once the system runs end to end._

| Project | What it does |
|---|---|
| `src/Payments.Producer` | Sends `PaymentReceived` messages to a Service Bus queue. Modes: `normal`, `duplicate-same-message-id`, `duplicate-new-message-id`. |
| `src/Payments.Ledger` | Consumes the queue and records credits in SQL Server. Handler chosen by config: `Naive`, `IdempotentByMessageId`, `IdempotentByPaymentId`. |
| `src/Payments.Api` | `GET /accounts/{id}/balance`, `GET /verify`, health endpoints. |
| `src/Payments.Core` | Shared library: message contract, EF Core model, the three handlers, the verify query. |
| `tests/Payments.Tests` | Handler tests against a real SQL Server container. |

## Experiments

_TODO: real `/verify` output pasted for each run._

| # | Handler | Producer mode | Replicas | Expected | Result |
|---|---|---|---|---|---|
| 1 | `Naive` | `normal` | 3 | inconsistent | _TODO_ |
| 2 | `IdempotentByMessageId` | `duplicate-same-message-id` | 3 | consistent | _TODO_ |
| 3 | `IdempotentByMessageId` | `duplicate-new-message-id` | 3 | inconsistent | _TODO_ |
| 4 | `IdempotentByPaymentId` | `duplicate-new-message-id` | 3 | consistent | _TODO_ |
| 5 | `IdempotentByPaymentId` | `duplicate-new-message-id`, pod deleted mid-run | 3 | consistent, nothing lost | _TODO_ |

## What I learned

_To be written by me. Prompts:_

- Why did the naive handler pass every test I would normally have written?
- What is peek-lock, and what happened to the message when the lock expired?
- Why is "check, then write" not enough, and what does the database do that my code could not?
- Why did deduplicating on `MessageId` still double-credit in experiment 3?
- Readiness vs liveness: what did each one do for me during the pod-delete experiment?
- How does a pod reach Service Bus without a secret?
- What surprised me about running this on AKS compared with on-premises?

## Cost

_TODO: per day running and stopped, from the bill or the pricing calculator, with the date._

## Run it locally

Needs Docker with Compose, and `curl`. The .NET SDK is only needed for `make test`.

```sh
cp .env.example .env      # then edit it: accept the licences, choose a local SQL password
make exp-01               # builds, starts everything, runs experiment 1, prints /verify
make down                 # stop and delete the local data
```

On local Kubernetes instead (needs `kind` and `kubectl`): `make kind-up`, then `make exp-k8s`
for all five experiments, and `make kind-down` to delete the cluster.

While the Compose stack is up: the Api is on <http://localhost:18080/verify> and the telemetry dashboard on
<http://localhost:18888>. Run `make` to list every target.

## How this was built

Built with an AI coding agent; experiments designed and verified by me.

# Experiment output: kind cluster, 2026-12-03

Unedited output of the scripts in `experiments/kind/`: one node, 3 ledger replicas, queue lock 10 s,
first delivery delayed 15 s, 10 payments per run.

## 01-naive

```
== Experiment: handler=Naive producer=normal payments=10 ledger-replicas=3 (context kind-double-credit)
== Clean start
== Waiting for the workloads
  ready: sql
  ready: servicebus-emulator
  ready: api (schema migrated)
  ready: ledger x3
== Sending (Job producer)
      Sent 10 payments as 10 messages (mode=Normal)
== Waiting for the ledger to go quiet
  credit rows: 0
  credit rows: 10
  credit rows: 20
== GET /verify
{
  "paymentsSent": 10,
  "creditRows": 20,
  "mismatches": [
    {
      "accountId": "acc-1",
      "expected": 25.00,
      "actual": 50.00
    },
    {
      "accountId": "acc-2",
      "expected": 27.00,
      "actual": 54.00
    },
    {
      "accountId": "acc-3",
      "expected": 29.00,
      "actual": 58.00
    },
    {
      "accountId": "acc-4",
      "expected": 31.00,
      "actual": 62.00
    },
    {
      "accountId": "acc-5",
      "expected": 33.00,
      "actual": 66.00
    }
  ],
  "consistent": false
}
== Result: consistent=false, as expected.

```

## 02-message-id-same-id

```
== Experiment: handler=IdempotentByMessageId producer=duplicate-same-message-id payments=10 ledger-replicas=3 (context kind-double-credit)
== Clean start
== Waiting for the workloads
  ready: sql
  ready: servicebus-emulator
  ready: api (schema migrated)
  ready: ledger x3
== Sending (Job producer)
      Sent 10 payments as 20 messages (mode=DuplicateSameMessageId)
== Waiting for the ledger to go quiet
  credit rows: 0
  credit rows: 10
== GET /verify
{
  "paymentsSent": 10,
  "creditRows": 10,
  "mismatches": [],
  "consistent": true
}
== Result: consistent=true, as expected.
```

## 03-message-id-new-id

```
== Experiment: handler=IdempotentByMessageId producer=duplicate-new-message-id payments=10 ledger-replicas=3 (context kind-double-credit)
== Clean start
== Waiting for the workloads
  ready: sql
  ready: servicebus-emulator
  ready: api (schema migrated)
  ready: ledger x3
== Sending (Job producer)
      Sent 10 payments as 20 messages (mode=DuplicateNewMessageId)
== Waiting for the ledger to go quiet
  credit rows: 0
  credit rows: 20
== GET /verify
{
  "paymentsSent": 10,
  "creditRows": 20,
  "mismatches": [
    {
      "accountId": "acc-1",
      "expected": 25.00,
      "actual": 50.00
    },
    {
      "accountId": "acc-2",
      "expected": 27.00,
      "actual": 54.00
    },
    {
      "accountId": "acc-3",
      "expected": 29.00,
      "actual": 58.00
    },
    {
      "accountId": "acc-4",
      "expected": 31.00,
      "actual": 62.00
    },
    {
      "accountId": "acc-5",
      "expected": 33.00,
      "actual": 66.00
    }
  ],
  "consistent": false
}
== Result: consistent=false, as expected.
```

## 04-payment-id-new-id

```
== Experiment: handler=IdempotentByPaymentId producer=duplicate-new-message-id payments=10 ledger-replicas=3 (context kind-double-credit)
== Clean start
== Waiting for the workloads
  ready: sql
  ready: servicebus-emulator
  ready: api (schema migrated)
  ready: ledger x3
== Sending (Job producer)
      Sent 10 payments as 20 messages (mode=DuplicateNewMessageId)
== Waiting for the ledger to go quiet
  credit rows: 0
  credit rows: 10
== GET /verify
{
  "paymentsSent": 10,
  "creditRows": 10,
  "mismatches": [],
  "consistent": true
}
== Result: consistent=true, as expected.
```

## 05-payment-id-pod-delete

```
== Experiment: handler=IdempotentByPaymentId producer=duplicate-new-message-id payments=10 ledger-replicas=3 (context kind-double-credit)
== Clean start
== Waiting for the workloads
  ready: sql
  ready: servicebus-emulator
  ready: api (schema migrated)
  ready: ledger x3
== Sending (Job producer)
      Sent 10 payments as 20 messages (mode=DuplicateNewMessageId)
== Deleting ledger-6dc578b69d-g9jc8 while it is holding messages
pod "ledger-6dc578b69d-g9jc8" deleted from double-credit namespace
== Waiting for the ledger to go quiet
  credit rows: 0
  credit rows: 10
== GET /verify
{
  "paymentsSent": 10,
  "creditRows": 10,
  "mismatches": [],
  "consistent": true
}
== Result: consistent=true, as expected.
```

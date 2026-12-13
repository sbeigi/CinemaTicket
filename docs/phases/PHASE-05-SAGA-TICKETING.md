# Phase 5 · Saga, compensation, and Ticketing

Status: In progress. Phase 4 passed its local gate with 238 tests.

| Ownership | Assignment |
| --- | --- |
| Root | Fulfillment saga, routing, migrations for Fulfillment, host/CI integration, and end-to-end tests |
| Luna High | Payments-owned refund command, simulator receipt and recovery |
| Luna High | Ticketing module and Booking read contract for payment-confirmed seats |

Fulfillment owns a durable process per reservation and a transactional Inbox. It observes reservation lifecycle, capture, and Booking disposition. A valid disposition is sufficient to schedule fulfillment, regardless of message arrival order. It uses a stable persisted operation ID and leased/fenced work for each external module effect. Ticketing independently checks payment-bound Booking confirmation. Payments independently checks captured funds and the unsuccessful Booking disposition. The same work is safe to repeat after a downstream commit and a failed or interrupted saga completion.

The Saga consumes the existing durable payment-disposition queue, which can contain Phase 4 deliveries. It also subscribes to the capture exchange and the existing reservation event exchange without replacing independent confirmation or inspection queues.

Acceptance criteria cover capture-to-ticket and late-capture-to-refund, out-of-order delivery, duplicates, stable operation and message IDs, terminal conflict handling, restart/rollback recovery, historical migrations, and full locally verified Release, PostgreSQL, RabbitMQ, audit, EF, CI syntax, Compose and diff gates.

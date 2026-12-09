# ADR-0001: Choose a Modular Monolith

**Status:** Accepted

## Context

The initial system needs clear domain ownership while remaining small enough to build, test, and deploy as one service. Microservices would add network, deployment, and operational complexity before independent scaling or deployment needs are known.

## Decision

Use a Modular Monolith with explicit module boundaries, inward dependency direction, and one API composition root.

## Consequences

The system has one deployable unit and can enforce module rules in-process. Modules can be extracted later only when evidence and an approved architectural decision justify the operational cost.

# ADR-0005: Catalog aggregate boundaries

**Status:** Accepted

Cinema, Auditorium and Movie are independent aggregate roots. Auditorium references Cinema by ID and owns its physical Seat entities. A screening's inventory belongs to Scheduling/Booking and must eventually retain an immutable layout snapshot. This keeps local layout invariants atomic without serializing high-frequency reservation traffic through the Catalog aggregate. Cinema existence, auditorium name uniqueness and screening dependencies require application, persistence or cross-module coordination.

Retained seats keep their IDs through attribute changes. Replacing the ID of an otherwise unchanged seat is rejected. A new ID with changed attributes is interpreted as removing one seat and adding another. Physical identity cannot be inferred reliably from mutable attributes. Persistence and Scheduling must enforce historical ownership and coordinate layout references.

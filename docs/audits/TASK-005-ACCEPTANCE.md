# Task 005 and 005.1 acceptance evidence

Verification: restore succeeded, build succeeded with zero warnings/errors, 44 unit, 20 integration and 16 architecture tests passed, and NuGet audit reported no vulnerable packages.

| Requirement | Source | Test / evidence | Status |
|---|---|---|---|
| Cinema creation and lifecycle | `Cinemas/Cinema.cs` | `Cinema_lifecycle_records_only_successful_deactivation` | VERIFIED |
| Auditorium layout and lifecycle | `Auditoriums/Auditorium.cs` | `Auditorium_validates_layout_atomically_and_versions_changes` | VERIFIED |
| Reordered layout unchanged | `Auditoriums/Auditorium.cs` | `Reordering_identical_layout_is_an_idempotent_no_op` | VERIFIED |
| Changed attributes preserve identity | `Auditoriums/Auditorium.cs` | `Changes_keep_identity_and_increment_layout_version` | VERIFIED |
| Reject unchanged seat ID replacement atomically | `Auditoriums/Auditorium.cs` | `Identity_replacement_for_unchanged_seat_is_rejected_atomically` | VERIFIED |
| All-disabled activation rejection | `Auditoriums/Auditorium.cs` | `All_disabled_layout_cannot_be_activated` | VERIFIED |
| Invalid row, position and type | `Auditoriums/Auditorium.cs` | `Invalid_seat_is_rejected_without_state_change` | VERIFIED |
| Movie duration and archive | `Movies/Movie.cs` | `Movie_rejects_nonpositive_duration`, `Movie_archive_prevents_reactivation_and_records_event` | VERIFIED |
| No production test endpoints | `src/Hosts/CinemaTicket.Api/Program.cs` | `Production_flag_does_not_register_test_endpoints` | VERIFIED |
| Domain dependency boundaries | `Catalog.Domain.csproj` | `Compiled_production_assemblies_obey_dependency_boundaries` | VERIFIED |
| Full independent coverage of each Task 005 and 005.1 criterion | Catalog domain and tests | Missing independent duplicate ID/position, removal, invalid ID, full event payload, public mutation and lifecycle cases | NOT_VERIFIED |
| EF materialization and PostgreSQL mapping | Catalog domain | Real mapping/provider tests intentionally assigned to Task 006 | DEFERRED_TO_TASK_006 |

## Task 005.2 additional evidence

| Requirement | Source | Test method | Status |
|---|---|---|---|
| Duplicate SeatId | `Auditoriums/Auditorium.cs` | `Duplicate_seat_data_is_rejected_without_changing_layout_or_events` (id) | VERIFIED |
| Duplicate seat number | `Auditoriums/Auditorium.cs` | `Duplicate_seat_data_is_rejected_without_changing_layout_or_events` (number) | VERIFIED |
| Duplicate physical position | `Auditoriums/Auditorium.cs` | `Duplicate_seat_data_is_rejected_without_changing_layout_or_events` (position) | VERIFIED |
| Removal increments version and retains ID | `Auditoriums/Auditorium.cs` | `Removing_seat_increments_version_and_preserves_retained_identity` | VERIFIED |
| New ID with changed attributes | `Auditoriums/Auditorium.cs` | `New_id_and_changed_attributes_are_treated_as_removal_and_addition` | VERIFIED |
| Default IDs and null names | Aggregate factory methods | `Default_ids_and_null_names_are_rejected` | VERIFIED |
| Event payloads, timestamps, order | Aggregate events | `Event_payloads_and_order_use_utc_and_original_identifiers` | VERIFIED |
| Public property setters and collection access | Aggregate and Seat types | `Public_aggregate_and_seat_properties_cannot_be_set` | VERIFIED |
| Complete individual mapping of Task 005/005.1 criteria | All Catalog types | Further matrix rows and tests required | NOT_VERIFIED |

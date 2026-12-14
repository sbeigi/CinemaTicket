\set ON_ERROR_STOP on

BEGIN;

INSERT INTO scheduling.screenings
    (id, cinema_id, auditorium_id, movie_id, starts_at_utc, layout_version)
VALUES
    (:'screening_id'::uuid, :'cinema_id'::uuid, :'auditorium_id'::uuid, :'movie_id'::uuid,
     clock_timestamp() + interval '1 day', 1);

INSERT INTO scheduling.screening_seats
    (screening_id, seat_id, number, row_number, position, category)
SELECT :'screening_id'::uuid,
       md5(:'screening_id' || ':seat:' || n::text)::uuid,
       'A' || n::text, 1, n, 'Standard'
FROM generate_series(1, :'seat_count'::integer) AS n;

COMMIT;

SELECT :'screening_id' AS screening_id,
       string_agg(seat_id::text, ',' ORDER BY position) AS seat_ids
FROM scheduling.screening_seats
WHERE screening_id = :'screening_id'::uuid;

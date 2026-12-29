CREATE OR REPLACE PROCEDURE deed_reset_sequences()
LANGUAGE plpgsql
AS $$
DECLARE
    col record;
    sequence_name text;
    max_id bigint;
BEGIN
    FOR col IN
        SELECT c.table_name AS tbl, c.column_name AS clm
        FROM information_schema.columns c
        JOIN information_schema.tables t
            ON t.table_schema = c.table_schema AND t.table_name = c.table_name
        WHERE c.table_schema = 'public'
          AND t.table_type = 'BASE TABLE'
          AND (c.is_identity = 'YES' OR c.column_default LIKE 'nextval(%')
    LOOP
        sequence_name := pg_get_serial_sequence(format('public.%I', col.tbl), col.clm);

        IF sequence_name IS NULL THEN
            CONTINUE;
        END IF;

        EXECUTE format('SELECT COALESCE(MAX(%I), 0) FROM public.%I', col.clm, col.tbl) INTO max_id;

        IF max_id > 0 THEN
            PERFORM setval(sequence_name, max_id, true);
        ELSE
            PERFORM setval(sequence_name, 1, false);
        END IF;
    END LOOP;
END;
$$;

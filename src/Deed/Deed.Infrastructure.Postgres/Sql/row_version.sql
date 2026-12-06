CREATE SEQUENCE IF NOT EXISTS deed_row_version_seq;

CREATE OR REPLACE FUNCTION deed_set_row_version()
RETURNS trigger
LANGUAGE plpgsql
AS $$
BEGIN
    NEW."RowVersion" := int8send(nextval('deed_row_version_seq'));
    RETURN NEW;
END;
$$;

DROP TRIGGER IF EXISTS trg_capitals_row_version ON "Capitals";
CREATE TRIGGER trg_capitals_row_version
    BEFORE INSERT OR UPDATE ON "Capitals"
    FOR EACH ROW EXECUTE FUNCTION deed_set_row_version();

DROP TRIGGER IF EXISTS trg_transfer_requests_row_version ON "TransferRequests";
CREATE TRIGGER trg_transfer_requests_row_version
    BEFORE INSERT OR UPDATE ON "TransferRequests"
    FOR EACH ROW EXECUTE FUNCTION deed_set_row_version();

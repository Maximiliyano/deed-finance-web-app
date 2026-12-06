DROP TRIGGER IF EXISTS trg_transfer_requests_row_version ON "TransferRequests";
DROP TRIGGER IF EXISTS trg_capitals_row_version ON "Capitals";
DROP FUNCTION IF EXISTS deed_set_row_version();
DROP SEQUENCE IF EXISTS deed_row_version_seq;

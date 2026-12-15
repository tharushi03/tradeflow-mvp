-- TradeFlow reference schema (PostgreSQL 16)
-- Generated from the SQLAlchemy models in backend/app/models.
-- Kept in sync with db/migrations — the migrations are the source of truth;
-- this file is for reading and reviewing only. Do not apply it by hand.
--
-- Note: "trade_date not in the future" is enforced in the validation layer (#17),
-- because CHECK constraints cannot reference now().

CREATE TABLE import_runs (
	id BIGSERIAL NOT NULL, 
	file_name VARCHAR(255) NOT NULL, 
	file_format VARCHAR(4) NOT NULL, 
	imported_by VARCHAR(64) NOT NULL, 
	status VARCHAR(10) DEFAULT 'RUNNING' NOT NULL, 
	total_rows INTEGER DEFAULT '0' NOT NULL, 
	accepted_count INTEGER DEFAULT '0' NOT NULL, 
	rejected_count INTEGER DEFAULT '0' NOT NULL, 
	started_at TIMESTAMP WITH TIME ZONE DEFAULT now() NOT NULL, 
	finished_at TIMESTAMP WITH TIME ZONE, 
	CONSTRAINT pk_import_runs PRIMARY KEY (id), 
	CONSTRAINT ck_import_runs_file_format_valid CHECK (file_format IN ('CSV', 'JSON')), 
	CONSTRAINT ck_import_runs_status_valid CHECK (status IN ('RUNNING', 'COMPLETED', 'FAILED')), 
	CONSTRAINT ck_import_runs_counts_non_negative CHECK (total_rows >= 0 AND accepted_count >= 0 AND rejected_count >= 0)
);

CREATE INDEX ix_import_runs_started_at ON import_runs (started_at);

CREATE TABLE rejected_rows (
	id BIGSERIAL NOT NULL, 
	import_run_id BIGINT NOT NULL, 
	row_number INTEGER NOT NULL, 
	raw_data JSONB NOT NULL, 
	reason_code VARCHAR(64) NOT NULL, 
	reason_detail TEXT, 
	created_at TIMESTAMP WITH TIME ZONE DEFAULT now() NOT NULL, 
	CONSTRAINT pk_rejected_rows PRIMARY KEY (id), 
	CONSTRAINT fk_rejected_rows_import_run_id_import_runs FOREIGN KEY(import_run_id) REFERENCES import_runs (id) ON DELETE CASCADE
);

CREATE INDEX ix_rejected_rows_import_run_id ON rejected_rows (import_run_id);

CREATE INDEX ix_rejected_rows_reason_code ON rejected_rows (reason_code);

CREATE TABLE trades (
	id BIGSERIAL NOT NULL, 
	trade_id VARCHAR(64) NOT NULL, 
	trade_date DATE NOT NULL, 
	settlement_date DATE, 
	instrument VARCHAR(32) NOT NULL, 
	side VARCHAR(4) NOT NULL, 
	quantity NUMERIC(20, 4) NOT NULL, 
	price NUMERIC(20, 6) NOT NULL, 
	currency CHAR(3) NOT NULL, 
	counterparty VARCHAR(128) NOT NULL, 
	trader VARCHAR(64) NOT NULL, 
	status VARCHAR(10) DEFAULT 'NEW' NOT NULL, 
	import_run_id BIGINT, 
	created_at TIMESTAMP WITH TIME ZONE DEFAULT now() NOT NULL, 
	updated_at TIMESTAMP WITH TIME ZONE DEFAULT now() NOT NULL, 
	CONSTRAINT pk_trades PRIMARY KEY (id), 
	CONSTRAINT ck_trades_side_valid CHECK (side IN ('BUY', 'SELL')), 
	CONSTRAINT ck_trades_status_valid CHECK (status IN ('NEW', 'AMENDED', 'CANCELLED')), 
	CONSTRAINT ck_trades_quantity_positive CHECK (quantity > 0), 
	CONSTRAINT ck_trades_price_positive CHECK (price > 0), 
	CONSTRAINT ck_trades_currency_iso CHECK (currency ~ '^[A-Z]{3}$'), 
	CONSTRAINT ck_trades_settlement_after_trade CHECK (settlement_date IS NULL OR settlement_date >= trade_date), 
	CONSTRAINT uq_trades_trade_id UNIQUE (trade_id), 
	CONSTRAINT fk_trades_import_run_id_import_runs FOREIGN KEY(import_run_id) REFERENCES import_runs (id) ON DELETE SET NULL
);

CREATE INDEX ix_trades_import_run_id ON trades (import_run_id);

CREATE INDEX ix_trades_instrument ON trades (instrument);

CREATE INDEX ix_trades_side ON trades (side);

CREATE INDEX ix_trades_status ON trades (status);

CREATE INDEX ix_trades_trade_date ON trades (trade_date);

CREATE TABLE audit_log (
	id BIGSERIAL NOT NULL, 
	trade_id BIGINT NOT NULL, 
	action VARCHAR(10) NOT NULL, 
	changed_by VARCHAR(64) NOT NULL, 
	changed_at TIMESTAMP WITH TIME ZONE DEFAULT now() NOT NULL, 
	old_values JSONB, 
	new_values JSONB, 
	CONSTRAINT pk_audit_log PRIMARY KEY (id), 
	CONSTRAINT ck_audit_log_action_valid CHECK (action IN ('CREATE', 'AMEND', 'CANCEL', 'IMPORT')), 
	CONSTRAINT fk_audit_log_trade_id_trades FOREIGN KEY(trade_id) REFERENCES trades (id) ON DELETE RESTRICT
);

CREATE INDEX ix_audit_log_trade_changed ON audit_log (trade_id, changed_at);

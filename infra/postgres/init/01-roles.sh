#!/bin/bash
# Runs once, when the database volume is first created.
# Creates the role the API connects as (no rights beyond what migrations grant; cannot bypass row-level security)
# and a separate database for Keycloak.
set -euo pipefail
psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" \
  -v app_password="$LYNXI_APP_DB_PASSWORD" -v kc_password="$KEYCLOAK_DB_PASSWORD" <<'SQL'
CREATE ROLE lynxi_app LOGIN NOBYPASSRLS PASSWORD :'app_password';
CREATE ROLE keycloak LOGIN PASSWORD :'kc_password';
CREATE DATABASE keycloak OWNER keycloak;
SQL

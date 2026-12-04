\set ON_ERROR_STOP on
\getenv keycloak_password KEYCLOAK_DB_PASSWORD
\getenv profiles_password PROFILE_DB_PASSWORD
CREATE ROLE keycloak LOGIN PASSWORD :'keycloak_password';
CREATE ROLE profiles LOGIN PASSWORD :'profiles_password';
CREATE DATABASE keycloak OWNER keycloak;
CREATE DATABASE profiles OWNER profiles;
REVOKE ALL ON DATABASE keycloak FROM PUBLIC;
REVOKE ALL ON DATABASE profiles FROM PUBLIC;

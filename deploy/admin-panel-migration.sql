START TRANSACTION;


DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261017081131_AdminUserQuotas') THEN
    ALTER TABLE "Users" ADD "MonthlyRequestLimit" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261017081131_AdminUserQuotas') THEN
    ALTER TABLE "Users" ADD "MonthlyRequests" integer NOT NULL DEFAULT 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261017081131_AdminUserQuotas') THEN
    ALTER TABLE "Users" ADD "TotalRequests" bigint NOT NULL DEFAULT 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261017081131_AdminUserQuotas') THEN
    ALTER TABLE "Users" ADD "UsageMonth" integer NOT NULL DEFAULT 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261017081131_AdminUserQuotas') THEN
    CREATE TABLE "AdminAudits" (
        "Id" uuid NOT NULL,
        "ActorId" uuid NOT NULL,
        "UserId" uuid NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "PreviousActive" boolean NOT NULL,
        "Active" boolean NOT NULL,
        "PreviousLimit" integer,
        "Limit" integer,
        CONSTRAINT "PK_AdminAudits" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261017081131_AdminUserQuotas') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261017081131_AdminUserQuotas', '8.0.10');
    END IF;
END $EF$;
COMMIT;


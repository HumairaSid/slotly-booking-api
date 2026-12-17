using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Slotly.Api.Persistence.Migrations;

[DbContext(typeof(SlotlyDbContext))]
[Migration("20261216000000_InitialPersistence")]
public sealed class InitialPersistence : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql(
            """
            CREATE EXTENSION IF NOT EXISTS btree_gist;
            CREATE SCHEMA IF NOT EXISTS scheduling;
            CREATE SCHEMA IF NOT EXISTS booking;

            CREATE TABLE scheduling.instructors (
                "Id" uuid PRIMARY KEY,
                "TenantId" uuid NOT NULL,
                "Name" text NOT NULL,
                "TimeZoneId" text NOT NULL,
                CONSTRAINT ak_instructors_tenant_id_id UNIQUE ("TenantId", "Id")
            );

            CREATE TABLE scheduling.services (
                "Id" uuid PRIMARY KEY,
                "TenantId" uuid NOT NULL,
                "Name" text NOT NULL,
                "DurationMinutes" integer NOT NULL CHECK ("DurationMinutes" > 0),
                "DepositMinor" bigint NOT NULL CHECK ("DepositMinor" >= 0),
                "Currency" character varying(3) NOT NULL,
                CONSTRAINT ak_services_tenant_id_id UNIQUE ("TenantId", "Id")
            );

            CREATE TABLE scheduling.instructor_services (
                "TenantId" uuid NOT NULL,
                "InstructorId" uuid NOT NULL,
                "ServiceId" uuid NOT NULL,
                CONSTRAINT pk_instructor_services PRIMARY KEY ("TenantId", "InstructorId", "ServiceId"),
                CONSTRAINT fk_instructor_services_instructors FOREIGN KEY ("TenantId", "InstructorId")
                    REFERENCES scheduling.instructors ("TenantId", "Id") ON DELETE CASCADE,
                CONSTRAINT fk_instructor_services_services FOREIGN KEY ("TenantId", "ServiceId")
                    REFERENCES scheduling.services ("TenantId", "Id") ON DELETE CASCADE
            );

            CREATE TABLE scheduling.availability_rules (
                "Id" uuid PRIMARY KEY,
                "TenantId" uuid NOT NULL,
                "InstructorId" uuid NOT NULL,
                "DayOfWeek" integer NOT NULL,
                "StartTime" time without time zone NOT NULL,
                "EndTime" time without time zone NOT NULL,
                CONSTRAINT ck_availability_rules_time CHECK ("EndTime" > "StartTime"),
                CONSTRAINT fk_availability_rules_instructors FOREIGN KEY ("TenantId", "InstructorId")
                    REFERENCES scheduling.instructors ("TenantId", "Id") ON DELETE CASCADE
            );

            CREATE TABLE booking.customers (
                "TenantId" uuid NOT NULL,
                "Id" uuid NOT NULL,
                CONSTRAINT pk_customers PRIMARY KEY ("TenantId", "Id")
            );

            CREATE TABLE booking.bookings (
                "Id" uuid PRIMARY KEY,
                "TenantId" uuid NOT NULL,
                "ServiceId" uuid NOT NULL,
                "CustomerId" uuid NOT NULL,
                "InstructorId" uuid NOT NULL,
                "StartsAtUtc" timestamp with time zone NOT NULL,
                "EndsAtUtc" timestamp with time zone NOT NULL,
                "Status" integer NOT NULL CHECK ("Status" BETWEEN 0 AND 4),
                "CreatedAtUtc" timestamp with time zone NOT NULL,
                "UpdatedAtUtc" timestamp with time zone NOT NULL,
                "CancelledAtUtc" timestamp with time zone NULL,
                "CancellationReason" text NULL,
                "HoldExpiresAtUtc" timestamp with time zone NOT NULL,
                "DepositMinor" bigint NOT NULL CHECK ("DepositMinor" >= 0),
                "Currency" character varying(3) NOT NULL,
                "Version" integer NOT NULL,
                CONSTRAINT ck_bookings_time CHECK ("EndsAtUtc" > "StartsAtUtc"),
                CONSTRAINT ak_bookings_tenant_id_id UNIQUE ("TenantId", "Id"),
                CONSTRAINT fk_bookings_services FOREIGN KEY ("TenantId", "ServiceId")
                    REFERENCES scheduling.services ("TenantId", "Id"),
                CONSTRAINT fk_bookings_instructors FOREIGN KEY ("TenantId", "InstructorId")
                    REFERENCES scheduling.instructors ("TenantId", "Id"),
                CONSTRAINT fk_bookings_customers FOREIGN KEY ("TenantId", "CustomerId")
                    REFERENCES booking.customers ("TenantId", "Id"),
                CONSTRAINT ex_booking_instructor_time EXCLUDE USING gist (
                    "TenantId" WITH =,
                    "InstructorId" WITH =,
                    tstzrange("StartsAtUtc", "EndsAtUtc", '[)') WITH &&
                ) WHERE ("Status" IN (0, 1))
            );

            CREATE INDEX ix_bookings_tenant_instructor_start
                ON booking.bookings ("TenantId", "InstructorId", "StartsAtUtc");

            CREATE TABLE booking.booking_idempotency_records (
                "TenantId" uuid NOT NULL,
                "Key" text NOT NULL,
                "RequestHash" bytea NOT NULL CHECK (octet_length("RequestHash") = 32),
                "ResponseJson" jsonb NOT NULL,
                "CreatedAtUtc" timestamp with time zone NOT NULL,
                CONSTRAINT pk_booking_idempotency_records PRIMARY KEY ("TenantId", "Key")
            );
            """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql(
            """
            DROP SCHEMA booking CASCADE;
            DROP SCHEMA scheduling CASCADE;
            """);
}

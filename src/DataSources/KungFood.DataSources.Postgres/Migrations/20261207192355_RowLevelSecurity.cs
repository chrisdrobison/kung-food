using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KungFood.DataSources.Postgres.Migrations;

/// <inheritdoc />
public partial class _20261207192355_RowLevelSecurity : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            DO $$
            DECLARE existing pg_roles%ROWTYPE;
            BEGIN
                SELECT * INTO existing FROM pg_roles WHERE rolname = 'kungfood_app';
                IF NOT FOUND THEN
                    CREATE ROLE kungfood_app NOLOGIN NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE;
                ELSIF existing.rolsuper OR existing.rolbypassrls THEN
                    RAISE EXCEPTION 'Role kungfood_app must not be a superuser or bypass row-level security.';
                END IF;
            END $$;
            """);

        migrationBuilder.Sql(
            """
            CREATE FUNCTION public.kungfood_household_id() RETURNS uuid
                LANGUAGE sql STABLE
                AS $$ SELECT nullif(current_setting('kungfood.household_id', true), '')::uuid $$;

            CREATE FUNCTION public.kungfood_account_id() RETURNS uuid
                LANGUAGE sql STABLE
                AS $$ SELECT nullif(current_setting('kungfood.account_id', true), '')::uuid $$;
            """);

        migrationBuilder.Sql(
            """
            ALTER TABLE "Households" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "Households" FORCE ROW LEVEL SECURITY;
            CREATE POLICY household_isolation ON "Households"
                USING ("Id" = public.kungfood_household_id())
                WITH CHECK ("Id" = public.kungfood_household_id());

            ALTER TABLE "HouseholdMembers" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "HouseholdMembers" FORCE ROW LEVEL SECURITY;
            CREATE POLICY household_isolation ON "HouseholdMembers"
                USING ("HouseholdId" = public.kungfood_household_id())
                WITH CHECK ("HouseholdId" = public.kungfood_household_id());
            CREATE POLICY own_memberships_read ON "HouseholdMembers" FOR SELECT
                USING ("AccountId" = public.kungfood_account_id());

            ALTER TABLE "Eaters" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "Eaters" FORCE ROW LEVEL SECURITY;
            CREATE POLICY household_isolation ON "Eaters"
                USING ("HouseholdId" = public.kungfood_household_id())
                WITH CHECK ("HouseholdId" = public.kungfood_household_id());
            """);

        migrationBuilder.Sql(
            """
            GRANT USAGE ON SCHEMA public TO kungfood_app;
            GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO kungfood_app;
            REVOKE ALL ON "__EFMigrationsHistory" FROM kungfood_app;
            ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO kungfood_app;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            ALTER DEFAULT PRIVILEGES IN SCHEMA public REVOKE SELECT, INSERT, UPDATE, DELETE ON TABLES FROM kungfood_app;
            REVOKE ALL ON ALL TABLES IN SCHEMA public FROM kungfood_app;
            REVOKE USAGE ON SCHEMA public FROM kungfood_app;

            DROP POLICY household_isolation ON "Eaters";
            ALTER TABLE "Eaters" NO FORCE ROW LEVEL SECURITY;
            ALTER TABLE "Eaters" DISABLE ROW LEVEL SECURITY;

            DROP POLICY own_memberships_read ON "HouseholdMembers";
            DROP POLICY household_isolation ON "HouseholdMembers";
            ALTER TABLE "HouseholdMembers" NO FORCE ROW LEVEL SECURITY;
            ALTER TABLE "HouseholdMembers" DISABLE ROW LEVEL SECURITY;

            DROP POLICY household_isolation ON "Households";
            ALTER TABLE "Households" NO FORCE ROW LEVEL SECURITY;
            ALTER TABLE "Households" DISABLE ROW LEVEL SECURITY;

            DROP FUNCTION public.kungfood_account_id();
            DROP FUNCTION public.kungfood_household_id();
            """);
    }
}

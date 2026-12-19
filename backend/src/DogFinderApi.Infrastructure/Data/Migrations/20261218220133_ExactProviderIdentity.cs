using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DogFinderApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class ExactProviderIdentity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey("PK_AspNetUserLogins", "AspNetUserLogins");

            migrationBuilder.AlterColumn<string>(
                name: "ProviderKey",
                table: "AspNetUserLogins",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: false,
                collation: "Latin1_General_100_BIN2",
                oldClrType: typeof(string),
                oldType: "nvarchar(255)",
                oldMaxLength: 255);

            // Preserve all existing subjects, including trailing spaces.
            migrationBuilder.Sql("UPDATE [AspNetUserLogins] SET [ProviderKey] = [ProviderKey] + N'|';");

            migrationBuilder.AddPrimaryKey("PK_AspNetUserLogins", "AspNetUserLogins",
                new[] { "LoginProvider", "ProviderKey" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Validate before changing the schema so a rollback cannot merge accounts.
            // DATALENGTH includes trailing spaces, unlike LEN.
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [AspNetUserLogins] WHERE RIGHT([ProviderKey], 1) <> N'|')
                    THROW 51000, 'Invalid encoded provider key.', 1;
                IF EXISTS (
                    SELECT 1 FROM [AspNetUserLogins]
                    GROUP BY [LoginProvider], LEFT([ProviderKey], DATALENGTH([ProviderKey]) / 2 - 1) COLLATE DATABASE_DEFAULT
                    HAVING COUNT(*) > 1)
                    THROW 51001, 'Provider identities conflict under the previous collation.', 1;
                """);

            migrationBuilder.DropPrimaryKey("PK_AspNetUserLogins", "AspNetUserLogins");

            migrationBuilder.Sql("""
                UPDATE [AspNetUserLogins]
                SET [ProviderKey] = LEFT([ProviderKey], DATALENGTH([ProviderKey]) / 2 - 1);
                """);

            migrationBuilder.AlterColumn<string>(
                name: "ProviderKey",
                table: "AspNetUserLogins",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(256)",
                oldMaxLength: 256,
                oldCollation: "Latin1_General_100_BIN2");

            migrationBuilder.AddPrimaryKey("PK_AspNetUserLogins", "AspNetUserLogins",
                new[] { "LoginProvider", "ProviderKey" });
        }
    }
}

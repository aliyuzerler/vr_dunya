using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OpenSimGateway.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Faz14ModerationPrivacy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "account_deletion_requests",
                schema: "gateway",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    app_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    requested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    grace_period_ends_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_account_deletion_requests", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "bans",
                schema: "gateway",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    app_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reason_code = table.Column<int>(type: "integer", nullable: false),
                    case_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scope = table.Column<int>(type: "integer", nullable: false),
                    banned_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_bans", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "moderation_actions",
                schema: "gateway",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    case_id = table.Column<Guid>(type: "uuid", nullable: false),
                    moderator_app_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    action_kind = table.Column<int>(type: "integer", nullable: false),
                    reason_code = table.Column<int>(type: "integer", nullable: true),
                    notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_moderation_actions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "moderation_cases",
                schema: "gateway",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    reporter_app_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    target_type = table.Column<int>(type: "integer", nullable: false),
                    target_app_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    target_reference = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    reason_code = table.Column<int>(type: "integer", nullable: false),
                    description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    assigned_moderator_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    appeal_text = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    appealed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_moderation_cases", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "privacy_settings",
                schema: "gateway",
                columns: table => new
                {
                    app_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    allow_direct_messages = table.Column<int>(type: "integer", nullable: false),
                    show_online_status = table.Column<bool>(type: "boolean", nullable: false),
                    friend_list_visibility = table.Column<int>(type: "integer", nullable: false),
                    show_location = table.Column<bool>(type: "boolean", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_privacy_settings", x => x.app_user_id);
                });

            migrationBuilder.CreateTable(
                name: "user_blocks",
                schema: "gateway",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    app_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    blocked_app_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_blocks", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "user_mutes",
                schema: "gateway",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    app_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    muted_app_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_mutes", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_deletion_requests_user_status",
                schema: "gateway",
                table: "account_deletion_requests",
                columns: new[] { "app_user_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_bans_case",
                schema: "gateway",
                table: "bans",
                column: "case_id");

            migrationBuilder.CreateIndex(
                name: "ix_bans_user_revoked",
                schema: "gateway",
                table: "bans",
                columns: new[] { "app_user_id", "revoked_at" });

            migrationBuilder.CreateIndex(
                name: "ix_mod_actions_case",
                schema: "gateway",
                table: "moderation_actions",
                column: "case_id");

            migrationBuilder.CreateIndex(
                name: "ix_mod_actions_moderator",
                schema: "gateway",
                table: "moderation_actions",
                columns: new[] { "moderator_app_user_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_mod_cases_reporter",
                schema: "gateway",
                table: "moderation_cases",
                column: "reporter_app_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_mod_cases_status_created",
                schema: "gateway",
                table: "moderation_cases",
                columns: new[] { "status", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_user_blocks_blocked",
                schema: "gateway",
                table: "user_blocks",
                column: "blocked_app_user_id");

            migrationBuilder.CreateIndex(
                name: "ux_user_blocks_pair",
                schema: "gateway",
                table: "user_blocks",
                columns: new[] { "app_user_id", "blocked_app_user_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_user_mutes_muted",
                schema: "gateway",
                table: "user_mutes",
                column: "muted_app_user_id");

            migrationBuilder.CreateIndex(
                name: "ux_user_mutes_pair",
                schema: "gateway",
                table: "user_mutes",
                columns: new[] { "app_user_id", "muted_app_user_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "account_deletion_requests",
                schema: "gateway");

            migrationBuilder.DropTable(
                name: "bans",
                schema: "gateway");

            migrationBuilder.DropTable(
                name: "moderation_actions",
                schema: "gateway");

            migrationBuilder.DropTable(
                name: "moderation_cases",
                schema: "gateway");

            migrationBuilder.DropTable(
                name: "privacy_settings",
                schema: "gateway");

            migrationBuilder.DropTable(
                name: "user_blocks",
                schema: "gateway");

            migrationBuilder.DropTable(
                name: "user_mutes",
                schema: "gateway");
        }
    }
}

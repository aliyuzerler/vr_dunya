using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OpenSimGateway.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Faz13StoreEconomy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "entitlements",
                schema: "gateway",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    app_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    granted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_entitlements", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "ledger_entries",
                schema: "gateway",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    transaction_reference = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    account = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    direction = table.Column<int>(type: "integer", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ledger_entries", x => x.id);
                    table.CheckConstraint("ck_ledger_amount_positive", "amount > 0");
                });

            migrationBuilder.CreateTable(
                name: "orders",
                schema: "gateway",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    app_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    price = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    idempotency_key = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    provider_reference = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_orders", x => x.id);
                    table.CheckConstraint("ck_orders_price_positive", "price > 0");
                });

            migrationBuilder.CreateTable(
                name: "products",
                schema: "gateway",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sku = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    kind = table.Column<int>(type: "integer", nullable: false),
                    name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    description = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    price = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_products", x => x.id);
                    table.CheckConstraint("ck_products_price_positive", "price > 0");
                });

            migrationBuilder.CreateTable(
                name: "wallet_transactions",
                schema: "gateway",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    wallet_id = table.Column<Guid>(type: "uuid", nullable: false),
                    Sequence = table.Column<long>(type: "bigint", nullable: false),
                    reference = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    idempotency_key = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    kind = table.Column<int>(type: "integer", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_wallet_transactions", x => x.id);
                    table.CheckConstraint("ck_wallet_tx_amount_positive", "amount > 0");
                });

            migrationBuilder.CreateTable(
                name: "wallets",
                schema: "gateway",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    app_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    balance = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_wallets", x => x.id);
                    table.CheckConstraint("ck_wallets_balance_nonnegative", "balance >= 0");
                });

            migrationBuilder.CreateIndex(
                name: "ix_entitlements_app_user",
                schema: "gateway",
                table: "entitlements",
                column: "app_user_id");

            migrationBuilder.CreateIndex(
                name: "ux_entitlements_user_product",
                schema: "gateway",
                table: "entitlements",
                columns: new[] { "app_user_id", "product_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_ledger_entries_reference",
                schema: "gateway",
                table: "ledger_entries",
                column: "transaction_reference");

            migrationBuilder.CreateIndex(
                name: "ux_ledger_entries_ref_direction",
                schema: "gateway",
                table: "ledger_entries",
                columns: new[] { "transaction_reference", "direction" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_orders_user_created",
                schema: "gateway",
                table: "orders",
                columns: new[] { "app_user_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ux_orders_user_idemkey",
                schema: "gateway",
                table: "orders",
                columns: new[] { "app_user_id", "idempotency_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_products_sku",
                schema: "gateway",
                table: "products",
                column: "sku",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_wallet_tx_wallet_created",
                schema: "gateway",
                table: "wallet_transactions",
                columns: new[] { "wallet_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ux_wallet_transactions_idemkey",
                schema: "gateway",
                table: "wallet_transactions",
                column: "idempotency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_wallet_transactions_reference",
                schema: "gateway",
                table: "wallet_transactions",
                column: "reference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_wallets_app_user",
                schema: "gateway",
                table: "wallets",
                column: "app_user_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "entitlements",
                schema: "gateway");

            migrationBuilder.DropTable(
                name: "ledger_entries",
                schema: "gateway");

            migrationBuilder.DropTable(
                name: "orders",
                schema: "gateway");

            migrationBuilder.DropTable(
                name: "products",
                schema: "gateway");

            migrationBuilder.DropTable(
                name: "wallet_transactions",
                schema: "gateway");

            migrationBuilder.DropTable(
                name: "wallets",
                schema: "gateway");
        }
    }
}

using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pelican.Proxy.PelicanData.Migrations
{
    /// <inheritdoc />
    public partial class AddRefundNotifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            if (ActiveProvider == "MySql.EntityFrameworkCore")
            {
                migrationBuilder.Sql("""
                    SET @pelican_refund_queue_ddl = IF(
                        EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS
                            WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'pelican_payment_notifications'
                                AND COLUMN_NAME = 'RefundId'),
                        'SELECT 1',
                        'ALTER TABLE pelican_payment_notifications ADD COLUMN RefundId char(36) NOT NULL DEFAULT ''00000000-0000-0000-0000-000000000000'''
                    );
                    PREPARE pelican_refund_queue_stmt FROM @pelican_refund_queue_ddl;
                    EXECUTE pelican_refund_queue_stmt;
                    DEALLOCATE PREPARE pelican_refund_queue_stmt;

                    SET @pelican_refund_queue_ddl = IF(
                        EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.STATISTICS
                            WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'pelican_payment_notifications'
                                AND INDEX_NAME = 'IX_pelican_payment_notifications_PaperId_RefundId'),
                        'SELECT 1',
                        'ALTER TABLE pelican_payment_notifications ADD UNIQUE INDEX IX_pelican_payment_notifications_PaperId_RefundId (PaperId, RefundId)'
                    );
                    PREPARE pelican_refund_queue_stmt FROM @pelican_refund_queue_ddl;
                    EXECUTE pelican_refund_queue_stmt;
                    DEALLOCATE PREPARE pelican_refund_queue_stmt;

                    SET @pelican_refund_queue_ddl = IF(
                        EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.STATISTICS
                            WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'pelican_payment_notifications'
                                AND INDEX_NAME = 'IX_pelican_payment_notifications_PaperId'),
                        'ALTER TABLE pelican_payment_notifications DROP INDEX IX_pelican_payment_notifications_PaperId',
                        'SELECT 1'
                    );
                    PREPARE pelican_refund_queue_stmt FROM @pelican_refund_queue_ddl;
                    EXECUTE pelican_refund_queue_stmt;
                    DEALLOCATE PREPARE pelican_refund_queue_stmt;
                    """, suppressTransaction: true);
                return;
            }

            migrationBuilder.AddColumn<Guid>(
                name: "RefundId",
                table: "pelican_payment_notifications",
                type: "char(36)",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateIndex(
                name: "IX_pelican_payment_notifications_PaperId_RefundId",
                table: "pelican_payment_notifications",
                columns: new[] { "PaperId", "RefundId" },
                unique: true);

            // The replacement index must exist before dropping the original foreign-key index.
            migrationBuilder.DropIndex(
                name: "IX_pelican_payment_notifications_PaperId",
                table: "pelican_payment_notifications");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_pelican_payment_notifications_PaperId",
                table: "pelican_payment_notifications",
                column: "PaperId",
                unique: true);

            migrationBuilder.DropIndex(
                name: "IX_pelican_payment_notifications_PaperId_RefundId",
                table: "pelican_payment_notifications");

            migrationBuilder.DropColumn(
                name: "RefundId",
                table: "pelican_payment_notifications");
        }
    }
}

using HousingApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HousingApp.Infrastructure.Migrations;

public partial class InitialCreate : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "residence_halls",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Campus = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_residence_halls", x => x.Id));

        migrationBuilder.CreateTable(
            name: "supply_items",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Description = table.Column<string>(type: "text", nullable: true),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                DefaultMaximumQuantity = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_supply_items", x => x.Id));

        migrationBuilder.CreateTable(
            name: "users",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UniversityUserId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                DisplayName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Role = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_users", x => x.Id));

        migrationBuilder.CreateTable(
            name: "sections",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ResidenceHallId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Floor = table.Column<int>(type: "integer", nullable: true),
                IsActive = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_sections", x => x.Id);
                table.ForeignKey(
                    name: "FK_sections_residence_halls_ResidenceHallId",
                    column: x => x.ResidenceHallId,
                    principalTable: "residence_halls",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "audit_events",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ActorUserId = table.Column<Guid>(type: "uuid", nullable: true),
                Action = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ResourceType = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ResourceId = table.Column<string>(type: "text", nullable: true),
                Result = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                Timestamp = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                MetadataJson = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_audit_events", x => x.Id);
                table.ForeignKey(
                    name: "FK_audit_events_users_ActorUserId",
                    column: x => x.ActorUserId,
                    principalTable: "users",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "notification_preferences",
            columns: table => new
            {
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                PushEnabled = table.Column<bool>(type: "boolean", nullable: false),
                AnnouncementNotificationsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                MessageNotificationsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                RequestUpdateNotificationsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                ShowMessagePreview = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_notification_preferences", x => x.UserId);
                table.ForeignKey(
                    name: "FK_notification_preferences_users_UserId",
                    column: x => x.UserId,
                    principalTable: "users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "refresh_tokens",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                TokenHash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                RevokedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ReplacedByTokenHash = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_refresh_tokens", x => x.Id);
                table.ForeignKey(
                    name: "FK_refresh_tokens_users_UserId",
                    column: x => x.UserId,
                    principalTable: "users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "tasks",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                Description = table.Column<string>(type: "text", nullable: true),
                AssignedToUserId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                RelatedEntityType = table.Column<string>(type: "text", nullable: true),
                RelatedEntityId = table.Column<Guid>(type: "uuid", nullable: true),
                Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                Priority = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                DueAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_tasks", x => x.Id);
                table.ForeignKey(
                    name: "FK_tasks_users_AssignedToUserId",
                    column: x => x.AssignedToUserId,
                    principalTable: "users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_tasks_users_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "announcements",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AuthorId = table.Column<Guid>(type: "uuid", nullable: false),
                Title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                Body = table.Column<string>(type: "text", nullable: false),
                AudienceType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                ResidenceHallId = table.Column<Guid>(type: "uuid", nullable: false),
                SectionId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                IsActive = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_announcements", x => x.Id);
                table.ForeignKey(
                    name: "FK_announcements_residence_halls_ResidenceHallId",
                    column: x => x.ResidenceHallId,
                    principalTable: "residence_halls",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_announcements_sections_SectionId",
                    column: x => x.SectionId,
                    principalTable: "sections",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_announcements_users_AuthorId",
                    column: x => x.AuthorId,
                    principalTable: "users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "conversations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                SectionId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_conversations", x => x.Id);
                table.ForeignKey(
                    name: "FK_conversations_sections_SectionId",
                    column: x => x.SectionId,
                    principalTable: "sections",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "equipment",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ResidenceHallId = table.Column<Guid>(type: "uuid", nullable: false),
                SectionId = table.Column<Guid>(type: "uuid", nullable: true),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                AssetTag = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                QRCodeValue = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_equipment", x => x.Id);
                table.ForeignKey(
                    name: "FK_equipment_residence_halls_ResidenceHallId",
                    column: x => x.ResidenceHallId,
                    principalTable: "residence_halls",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_equipment_sections_SectionId",
                    column: x => x.SectionId,
                    principalTable: "sections",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "housing_assignments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                SectionId = table.Column<Guid>(type: "uuid", nullable: false),
                StartsAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                EndsAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_housing_assignments", x => x.Id);
                table.ForeignKey(
                    name: "FK_housing_assignments_sections_SectionId",
                    column: x => x.SectionId,
                    principalTable: "sections",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_housing_assignments_users_UserId",
                    column: x => x.UserId,
                    principalTable: "users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "staff_assignments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                ResidenceHallId = table.Column<Guid>(type: "uuid", nullable: false),
                SectionId = table.Column<Guid>(type: "uuid", nullable: true),
                StartsAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                EndsAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_staff_assignments", x => x.Id);
                table.ForeignKey(
                    name: "FK_staff_assignments_residence_halls_ResidenceHallId",
                    column: x => x.ResidenceHallId,
                    principalTable: "residence_halls",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_staff_assignments_sections_SectionId",
                    column: x => x.SectionId,
                    principalTable: "sections",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_staff_assignments_users_UserId",
                    column: x => x.UserId,
                    principalTable: "users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "supply_requests",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                SectionId = table.Column<Guid>(type: "uuid", nullable: false),
                Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                Notes = table.Column<string>(type: "text", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_supply_requests", x => x.Id);
                table.ForeignKey(
                    name: "FK_supply_requests_sections_SectionId",
                    column: x => x.SectionId,
                    principalTable: "sections",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_supply_requests_users_StudentId",
                    column: x => x.StudentId,
                    principalTable: "users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "conversation_members",
            columns: table => new
            {
                ConversationId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                JoinedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                LeftAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                IsModerator = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_conversation_members", x => new { x.ConversationId, x.UserId });
                table.ForeignKey(
                    name: "FK_conversation_members_conversations_ConversationId",
                    column: x => x.ConversationId,
                    principalTable: "conversations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_conversation_members_users_UserId",
                    column: x => x.UserId,
                    principalTable: "users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "messages",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ConversationId = table.Column<Guid>(type: "uuid", nullable: false),
                SenderId = table.Column<Guid>(type: "uuid", nullable: false),
                Body = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                EditedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_messages", x => x.Id);
                table.ForeignKey(
                    name: "FK_messages_conversations_ConversationId",
                    column: x => x.ConversationId,
                    principalTable: "conversations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_messages_users_SenderId",
                    column: x => x.SenderId,
                    principalTable: "users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "equipment_checkouts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EquipmentId = table.Column<Guid>(type: "uuid", nullable: false),
                BorrowerId = table.Column<Guid>(type: "uuid", nullable: false),
                ApprovedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                CheckedOutAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ExpectedReturnAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ReturnedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ReturnAcceptedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                ConditionNotes = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_equipment_checkouts", x => x.Id);
                table.ForeignKey(
                    name: "FK_equipment_checkouts_equipment_EquipmentId",
                    column: x => x.EquipmentId,
                    principalTable: "equipment",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_equipment_checkouts_users_ApprovedByUserId",
                    column: x => x.ApprovedByUserId,
                    principalTable: "users",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_equipment_checkouts_users_BorrowerId",
                    column: x => x.BorrowerId,
                    principalTable: "users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_equipment_checkouts_users_ReturnAcceptedByUserId",
                    column: x => x.ReturnAcceptedByUserId,
                    principalTable: "users",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "supply_request_items",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SupplyRequestId = table.Column<Guid>(type: "uuid", nullable: false),
                SupplyItemId = table.Column<Guid>(type: "uuid", nullable: false),
                Quantity = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_supply_request_items", x => x.Id);
                table.ForeignKey(
                    name: "FK_supply_request_items_supply_items_SupplyItemId",
                    column: x => x.SupplyItemId,
                    principalTable: "supply_items",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_supply_request_items_supply_requests_SupplyRequestId",
                    column: x => x.SupplyRequestId,
                    principalTable: "supply_requests",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(name: "IX_announcements_AuthorId", table: "announcements", column: "AuthorId");
        migrationBuilder.CreateIndex(name: "IX_announcements_ResidenceHallId", table: "announcements", column: "ResidenceHallId");
        migrationBuilder.CreateIndex(name: "IX_announcements_SectionId", table: "announcements", column: "SectionId");
        migrationBuilder.CreateIndex(name: "IX_audit_events_ActorUserId", table: "audit_events", column: "ActorUserId");
        migrationBuilder.CreateIndex(name: "IX_audit_events_Timestamp", table: "audit_events", column: "Timestamp");
        migrationBuilder.CreateIndex(name: "IX_conversation_members_UserId", table: "conversation_members", column: "UserId");
        migrationBuilder.CreateIndex(name: "IX_conversations_SectionId", table: "conversations", column: "SectionId");
        migrationBuilder.CreateIndex(name: "IX_equipment_AssetTag", table: "equipment", column: "AssetTag", unique: true);
        migrationBuilder.CreateIndex(name: "IX_equipment_ResidenceHallId", table: "equipment", column: "ResidenceHallId");
        migrationBuilder.CreateIndex(name: "IX_equipment_SectionId", table: "equipment", column: "SectionId");
        migrationBuilder.CreateIndex(name: "IX_equipment_checkouts_ApprovedByUserId", table: "equipment_checkouts", column: "ApprovedByUserId");
        migrationBuilder.CreateIndex(name: "IX_equipment_checkouts_BorrowerId", table: "equipment_checkouts", column: "BorrowerId");
        migrationBuilder.CreateIndex(name: "IX_equipment_checkouts_EquipmentId", table: "equipment_checkouts", column: "EquipmentId");
        migrationBuilder.CreateIndex(name: "IX_equipment_checkouts_ReturnAcceptedByUserId", table: "equipment_checkouts", column: "ReturnAcceptedByUserId");
        migrationBuilder.CreateIndex(name: "IX_housing_assignments_SectionId", table: "housing_assignments", column: "SectionId");
        migrationBuilder.CreateIndex(name: "IX_housing_assignments_UserId_Status", table: "housing_assignments", columns: new[] { "UserId", "Status" });
        migrationBuilder.CreateIndex(name: "IX_messages_ConversationId", table: "messages", column: "ConversationId");
        migrationBuilder.CreateIndex(name: "IX_messages_SenderId", table: "messages", column: "SenderId");
        migrationBuilder.CreateIndex(name: "IX_refresh_tokens_TokenHash", table: "refresh_tokens", column: "TokenHash", unique: true);
        migrationBuilder.CreateIndex(name: "IX_refresh_tokens_UserId", table: "refresh_tokens", column: "UserId");
        migrationBuilder.CreateIndex(name: "IX_sections_ResidenceHallId", table: "sections", column: "ResidenceHallId");
        migrationBuilder.CreateIndex(name: "IX_staff_assignments_ResidenceHallId", table: "staff_assignments", column: "ResidenceHallId");
        migrationBuilder.CreateIndex(name: "IX_staff_assignments_SectionId", table: "staff_assignments", column: "SectionId");
        migrationBuilder.CreateIndex(name: "IX_staff_assignments_UserId_Status", table: "staff_assignments", columns: new[] { "UserId", "Status" });
        migrationBuilder.CreateIndex(name: "IX_supply_request_items_SupplyItemId", table: "supply_request_items", column: "SupplyItemId");
        migrationBuilder.CreateIndex(name: "IX_supply_request_items_SupplyRequestId", table: "supply_request_items", column: "SupplyRequestId");
        migrationBuilder.CreateIndex(name: "IX_supply_requests_SectionId", table: "supply_requests", column: "SectionId");
        migrationBuilder.CreateIndex(name: "IX_supply_requests_StudentId", table: "supply_requests", column: "StudentId");
        migrationBuilder.CreateIndex(name: "IX_tasks_AssignedToUserId", table: "tasks", column: "AssignedToUserId");
        migrationBuilder.CreateIndex(name: "IX_tasks_CreatedByUserId", table: "tasks", column: "CreatedByUserId");
        migrationBuilder.CreateIndex(name: "IX_users_Email", table: "users", column: "Email", unique: true);
        migrationBuilder.CreateIndex(name: "IX_users_UniversityUserId", table: "users", column: "UniversityUserId", unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "announcements");
        migrationBuilder.DropTable(name: "audit_events");
        migrationBuilder.DropTable(name: "conversation_members");
        migrationBuilder.DropTable(name: "equipment_checkouts");
        migrationBuilder.DropTable(name: "housing_assignments");
        migrationBuilder.DropTable(name: "messages");
        migrationBuilder.DropTable(name: "notification_preferences");
        migrationBuilder.DropTable(name: "refresh_tokens");
        migrationBuilder.DropTable(name: "staff_assignments");
        migrationBuilder.DropTable(name: "supply_request_items");
        migrationBuilder.DropTable(name: "tasks");
        migrationBuilder.DropTable(name: "conversations");
        migrationBuilder.DropTable(name: "equipment");
        migrationBuilder.DropTable(name: "supply_requests");
        migrationBuilder.DropTable(name: "supply_items");
        migrationBuilder.DropTable(name: "sections");
        migrationBuilder.DropTable(name: "users");
        migrationBuilder.DropTable(name: "residence_halls");
    }
}

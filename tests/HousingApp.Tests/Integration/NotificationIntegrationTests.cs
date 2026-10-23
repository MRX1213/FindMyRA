using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HousingApp.Domain.Entities;
using HousingApp.Domain.Enums;
using HousingApp.Infrastructure.Data;
using HousingApp.Infrastructure.Data.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HousingApp.Tests.Integration;

public class NotificationIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public NotificationIntegrationTests(CustomWebApplicationFactory factory) => _factory = factory;

    private async Task<HttpClient> ClientForAsync(Guid userId)
    {
        var client = _factory.CreateClient();
        var token = await TestAuthHelper.LoginAsync(client, userId);
        TestAuthHelper.SetBearerToken(client, token);
        return client;
    }

    private async Task<JsonDocument> GetNotificationsAsync(HttpClient client, int page = 1, int pageSize = 20)
    {
        var response = await client.GetAsync($"/api/v1/notifications?page={page}&pageSize={pageSize}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }

    private static IReadOnlyList<JsonElement> Items(JsonDocument doc) =>
        doc.RootElement.GetProperty("items").EnumerateArray().ToList();

    [Fact]
    public async Task Direct_chat_message_notifies_other_active_member_not_sender()
    {
        var student = await ClientForAsync(DevelopmentSeedIds.Student1Id);
        var send = await student.PostAsJsonAsync(
            $"/api/v1/conversations/{DevelopmentSeedIds.DirectConversationId}/messages",
            new { body = "Secret chat body must never appear in notifications" });
        Assert.Equal(HttpStatusCode.Created, send.StatusCode);
        using var sendDoc = JsonDocument.Parse(await send.Content.ReadAsStringAsync());
        var messageId = sendDoc.RootElement.GetProperty("id").GetGuid();

        var ra = await ClientForAsync(DevelopmentSeedIds.RaNorthAId);
        using var raInbox = await GetNotificationsAsync(ra);
        var items = Items(raInbox);
        var match = Assert.Single(items, item =>
            item.GetProperty("eventType").GetString() == "ChatMessage" &&
            item.GetProperty("entityId").GetGuid() == messageId);
        Assert.Equal(DevelopmentSeedIds.DirectConversationId, match.GetProperty("relatedEntityId").GetGuid());
        Assert.Contains("/communication/", match.GetProperty("deepLinkPath").GetString());
        Assert.Equal("New message", match.GetProperty("title").GetString());
        Assert.Equal("You have new message", match.GetProperty("body").GetString());
        Assert.DoesNotContain("Secret chat body", match.GetProperty("title").GetString()!, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Secret chat body", match.GetProperty("body").GetString()!, StringComparison.OrdinalIgnoreCase);
        Assert.False(match.GetProperty("isRead").GetBoolean());

        using var studentInbox = await GetNotificationsAsync(student);
        Assert.DoesNotContain(
            Items(studentInbox),
            item => item.GetProperty("entityId").GetGuid() == messageId);

        var unread = await ra.GetAsync("/api/v1/notifications/unread-count");
        Assert.Equal(HttpStatusCode.OK, unread.StatusCode);
        using var unreadDoc = JsonDocument.Parse(await unread.Content.ReadAsStringAsync());
        Assert.True(unreadDoc.RootElement.GetProperty("unreadCount").GetInt32() >= 1);
    }

    [Fact]
    public async Task Group_chat_message_notifies_other_active_members_only()
    {
        var ra = await ClientForAsync(DevelopmentSeedIds.RaNorthAId);
        var send = await ra.PostAsJsonAsync(
            $"/api/v1/conversations/{DevelopmentSeedIds.SectionGroupConversationId}/messages",
            new { body = "Group announcement text stays private" });
        Assert.Equal(HttpStatusCode.Created, send.StatusCode);
        using var sendDoc = JsonDocument.Parse(await send.Content.ReadAsStringAsync());
        var messageId = sendDoc.RootElement.GetProperty("id").GetGuid();

        foreach (var recipientId in new[] { DevelopmentSeedIds.Student1Id, DevelopmentSeedIds.Student2Id })
        {
            var client = await ClientForAsync(recipientId);
            using var inbox = await GetNotificationsAsync(client);
            Assert.Contains(
                Items(inbox),
                item => item.GetProperty("eventType").GetString() == "ChatMessage" &&
                        item.GetProperty("entityId").GetGuid() == messageId);
        }

        using var senderInbox = await GetNotificationsAsync(ra);
        Assert.DoesNotContain(
            Items(senderInbox),
            item => item.GetProperty("entityId").GetGuid() == messageId);
    }

    [Fact]
    public async Task Removed_conversation_member_is_not_notified_for_new_messages()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
            var member = await db.ConversationMembersSet.SingleAsync(m =>
                m.ConversationId == DevelopmentSeedIds.SectionGroupConversationId &&
                m.UserId == DevelopmentSeedIds.Student2Id);
            member.LeftAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();
        }

        try
        {
            var ra = await ClientForAsync(DevelopmentSeedIds.RaNorthAId);
            var send = await ra.PostAsJsonAsync(
                $"/api/v1/conversations/{DevelopmentSeedIds.SectionGroupConversationId}/messages",
                new { body = "After removal" });
            Assert.Equal(HttpStatusCode.Created, send.StatusCode);
            using var sendDoc = JsonDocument.Parse(await send.Content.ReadAsStringAsync());
            var messageId = sendDoc.RootElement.GetProperty("id").GetGuid();

            var student2 = await ClientForAsync(DevelopmentSeedIds.Student2Id);
            using var inbox = await GetNotificationsAsync(student2);
            Assert.DoesNotContain(
                Items(inbox),
                item => item.GetProperty("entityId").GetGuid() == messageId);

            var student1 = await ClientForAsync(DevelopmentSeedIds.Student1Id);
            using var activeInbox = await GetNotificationsAsync(student1);
            Assert.Contains(
                Items(activeInbox),
                item => item.GetProperty("entityId").GetGuid() == messageId);
        }
        finally
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
            var member = await db.ConversationMembersSet.SingleAsync(m =>
                m.ConversationId == DevelopmentSeedIds.SectionGroupConversationId &&
                m.UserId == DevelopmentSeedIds.Student2Id);
            member.LeftAt = null;
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task Supply_submission_notifies_currently_assigned_section_RAs_not_unrelated_staff()
    {
        var studentId = await CreateStudentInSectionAsync(DevelopmentSeedIds.SectionId(1));
        var student = await ClientForAsync(studentId);
        var create = await student.PostAsJsonAsync("/api/v1/supply-requests", new
        {
            notes = "Need supplies",
            items = new[]
            {
                new { supplyItemId = DevelopmentSeedIds.ToiletPaperId, quantity = 1 }
            }
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        using var createDoc = JsonDocument.Parse(await create.Content.ReadAsStringAsync());
        var requestId = createDoc.RootElement.GetProperty("id").GetGuid();

        var assignedRa = await ClientForAsync(DevelopmentSeedIds.RaNorthAId);
        using var raInbox = await GetNotificationsAsync(assignedRa);
        Assert.Contains(
            Items(raInbox),
            item => item.GetProperty("eventType").GetString() == "SupplyRequestSubmitted" &&
                    item.GetProperty("entityId").GetGuid() == requestId);

        var unrelatedRa = await ClientForAsync(DevelopmentSeedIds.RaNorthBId);
        using var unrelatedInbox = await GetNotificationsAsync(unrelatedRa);
        Assert.DoesNotContain(
            Items(unrelatedInbox),
            item => item.GetProperty("entityId").GetGuid() == requestId);

        using var studentInbox = await GetNotificationsAsync(student);
        Assert.DoesNotContain(
            Items(studentInbox),
            item => item.GetProperty("entityId").GetGuid() == requestId);
    }

    [Theory]
    [InlineData(-1, 1, true, true)]
    [InlineData(-2, -1, true, false)]
    [InlineData(1, 2, true, false)]
    [InlineData(-1, 1, false, false)]
    public async Task Supply_submission_uses_current_assignment_time_not_notification_timestamp(
        int startsInDays, int endsInDays, bool userIsActive, bool shouldNotify)
    {
        var raId = Guid.NewGuid();
        var wallClockNow = DateTimeOffset.UtcNow;
        var notificationNow = _factory.Services.GetRequiredService<TimeProvider>().GetUtcNow();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
            db.UsersSet.Add(new User
            {
                Id = raId,
                UniversityUserId = $"notification-clock-ra-{raId:N}",
                Email = $"notification-clock-ra-{raId:N}@example.edu",
                NormalizedEmail = $"notification-clock-ra-{raId:N}@example.edu",
                DisplayName = "Notification Clock RA",
                Role = UserRole.RA,
                IsActive = userIsActive,
                CreatedAt = wallClockNow,
                UpdatedAt = wallClockNow
            });
            db.StaffAssignmentsSet.Add(new StaffAssignment
            {
                Id = Guid.NewGuid(),
                UserId = raId,
                ResidenceHallId = DevelopmentSeedIds.HallId(1),
                SectionId = DevelopmentSeedIds.SectionId(1),
                StartsAt = wallClockNow.AddDays(startsInDays),
                EndsAt = wallClockNow.AddDays(endsInDays),
                Status = AssignmentStatus.Active
            });
            await db.SaveChangesAsync();
        }

        var studentId = await CreateStudentInSectionAsync(DevelopmentSeedIds.SectionId(1));
        var student = await ClientForAsync(studentId);
        var create = await student.PostAsJsonAsync("/api/v1/supply-requests", new
        {
            items = new[]
            {
                new { supplyItemId = DevelopmentSeedIds.SmallTrashBagsId, quantity = 1 }
            }
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        using var createDoc = JsonDocument.Parse(await create.Content.ReadAsStringAsync());
        var requestId = createDoc.RootElement.GetProperty("id").GetGuid();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
            var notifications = await db.InAppNotifications
                .Where(n => n.RecipientUserId == raId && n.EntityId == requestId &&
                            n.EventType == NotificationEventType.SupplyRequestSubmitted)
                .ToListAsync();
            if (shouldNotify)
            {
                var notification = Assert.Single(notifications);
                Assert.Equal(notificationNow, notification.CreatedAt);
                Assert.Equal(1, await db.NotificationOutboxEntries
                    .CountAsync(entry => entry.NotificationId == notification.Id));
            }
            else
            {
                Assert.Empty(notifications);
            }
        }

        if (shouldNotify)
        {
            var ra = await ClientForAsync(raId);
            using var inbox = await GetNotificationsAsync(ra);
            Assert.Contains(Items(inbox), item => item.GetProperty("entityId").GetGuid() == requestId);
        }
    }

    [Fact]
    public async Task Expired_or_deactivated_RA_assignment_does_not_receive_supply_submission_notification()
    {
        Guid tempRaId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
            var now = DateTimeOffset.UtcNow;
            tempRaId = Guid.NewGuid();
            db.UsersSet.Add(new User
            {
                Id = tempRaId,
                UniversityUserId = $"expired-ra-{tempRaId:N}",
                Email = $"expired-ra-{tempRaId:N}@example.edu",
                NormalizedEmail = $"expired-ra-{tempRaId:N}@example.edu",
                DisplayName = "Expired RA",
                Role = UserRole.RA,
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now
            });
            db.StaffAssignmentsSet.Add(new StaffAssignment
            {
                Id = Guid.NewGuid(),
                UserId = tempRaId,
                ResidenceHallId = DevelopmentSeedIds.HallId(1),
                SectionId = DevelopmentSeedIds.SectionId(1),
                StartsAt = now.AddDays(-10),
                EndsAt = now.AddDays(-1),
                Status = AssignmentStatus.Active
            });
            await db.SaveChangesAsync();
        }

        var student = await ClientForAsync(DevelopmentSeedIds.Student1Id);
        var create = await student.PostAsJsonAsync("/api/v1/supply-requests", new
        {
            items = new[]
            {
                new { supplyItemId = DevelopmentSeedIds.SmallTrashBagsId, quantity = 1 }
            }
        });
        // May hit daily limit if prior test already submitted; create a fresh student when needed.
        if (create.StatusCode == HttpStatusCode.TooManyRequests)
        {
            var freshStudentId = await CreateStudentInSectionAsync(DevelopmentSeedIds.SectionId(1));
            student = await ClientForAsync(freshStudentId);
            create = await student.PostAsJsonAsync("/api/v1/supply-requests", new
            {
                items = new[]
                {
                    new { supplyItemId = DevelopmentSeedIds.SmallTrashBagsId, quantity = 1 }
                }
            });
        }

        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        using var createDoc = JsonDocument.Parse(await create.Content.ReadAsStringAsync());
        var requestId = createDoc.RootElement.GetProperty("id").GetGuid();

        var expiredRa = await ClientForAsync(tempRaId);
        using var inbox = await GetNotificationsAsync(expiredRa);
        Assert.DoesNotContain(
            Items(inbox),
            item => item.GetProperty("entityId").GetGuid() == requestId);
    }

    [Fact]
    public async Task Fulfillment_notifies_requesting_student_and_is_idempotent_on_retry()
    {
        var studentId = await CreateStudentInSectionAsync(DevelopmentSeedIds.SectionId(1));
        var student = await ClientForAsync(studentId);
        var create = await student.PostAsJsonAsync("/api/v1/supply-requests", new
        {
            items = new[]
            {
                new { supplyItemId = DevelopmentSeedIds.LargeTrashBagsId, quantity = 1 }
            }
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        using var createDoc = JsonDocument.Parse(await create.Content.ReadAsStringAsync());
        var requestId = createDoc.RootElement.GetProperty("id").GetGuid();

        var ra = await ClientForAsync(DevelopmentSeedIds.RaNorthAId);
        var fulfill1 = await ra.PutAsync($"/api/v1/supply-requests/{requestId}/fulfillment", null);
        Assert.Equal(HttpStatusCode.OK, fulfill1.StatusCode);
        var fulfill2 = await ra.PutAsync($"/api/v1/supply-requests/{requestId}/fulfillment", null);
        Assert.Equal(HttpStatusCode.OK, fulfill2.StatusCode);

        using var studentInbox = await GetNotificationsAsync(student);
        var fulfilled = Items(studentInbox)
            .Where(item =>
                item.GetProperty("eventType").GetString() == "SupplyRequestFulfilled" &&
                item.GetProperty("entityId").GetGuid() == requestId)
            .ToList();
        Assert.Single(fulfilled);

        using var raInbox = await GetNotificationsAsync(ra);
        Assert.DoesNotContain(
            Items(raInbox),
            item => item.GetProperty("eventType").GetString() == "SupplyRequestFulfilled" &&
                    item.GetProperty("entityId").GetGuid() == requestId);
    }

    [Fact]
    public async Task Chat_message_notification_dispatch_is_idempotent_for_same_message_recipient()
    {
        var student = await ClientForAsync(DevelopmentSeedIds.Student1Id);
        var send = await student.PostAsJsonAsync(
            $"/api/v1/conversations/{DevelopmentSeedIds.DirectConversationId}/messages",
            new { body = "Idempotent dispatch" });
        Assert.Equal(HttpStatusCode.Created, send.StatusCode);
        using var sendDoc = JsonDocument.Parse(await send.Content.ReadAsStringAsync());
        var messageId = sendDoc.RootElement.GetProperty("id").GetGuid();

        using (var scope = _factory.Services.CreateScope())
        {
            var dispatcher = scope.ServiceProvider.GetRequiredService<HousingApp.Application.Common.Interfaces.INotificationDispatchService>();
            await dispatcher.DispatchChatMessageAsync(
                messageId,
                DevelopmentSeedIds.DirectConversationId,
                DevelopmentSeedIds.Student1Id,
                CancellationToken.None);
            await scope.ServiceProvider.GetRequiredService<HousingDbContext>().SaveChangesAsync();
        }

        var ra = await ClientForAsync(DevelopmentSeedIds.RaNorthAId);
        using var inbox = await GetNotificationsAsync(ra);
        Assert.Single(
            Items(inbox).Where(item =>
                item.GetProperty("eventType").GetString() == "ChatMessage" &&
                item.GetProperty("entityId").GetGuid() == messageId));
    }

    [Fact]
    public async Task Failed_supply_create_does_not_emit_notifications()
    {
        var student = await ClientForAsync(DevelopmentSeedIds.Student1Id);
        var before = await CountNotificationsForAsync(DevelopmentSeedIds.RaNorthAId);

        var create = await student.PostAsJsonAsync("/api/v1/supply-requests", new
        {
            items = Array.Empty<object>()
        });
        Assert.Equal(HttpStatusCode.BadRequest, create.StatusCode);

        var after = await CountNotificationsForAsync(DevelopmentSeedIds.RaNorthAId);
        Assert.Equal(before, after);
    }

    [Fact]
    public async Task Mark_read_and_list_are_scoped_to_current_user_only()
    {
        var student = await ClientForAsync(DevelopmentSeedIds.Student1Id);
        var send = await student.PostAsJsonAsync(
            $"/api/v1/conversations/{DevelopmentSeedIds.DirectConversationId}/messages",
            new { body = "Ownership check" });
        Assert.Equal(HttpStatusCode.Created, send.StatusCode);
        using var sendDoc = JsonDocument.Parse(await send.Content.ReadAsStringAsync());
        var messageId = sendDoc.RootElement.GetProperty("id").GetGuid();

        var ra = await ClientForAsync(DevelopmentSeedIds.RaNorthAId);
        using var raInbox = await GetNotificationsAsync(ra);
        var notificationId = Items(raInbox)
            .Single(item => item.GetProperty("entityId").GetGuid() == messageId)
            .GetProperty("id")
            .GetGuid();

        var other = await ClientForAsync(DevelopmentSeedIds.Student2Id);
        var crossMark = await other.PostAsync($"/api/v1/notifications/{notificationId}/read", null);
        Assert.Equal(HttpStatusCode.NotFound, crossMark.StatusCode);

        var mark = await ra.PostAsync($"/api/v1/notifications/{notificationId}/read", null);
        Assert.Equal(HttpStatusCode.OK, mark.StatusCode);

        using var after = await GetNotificationsAsync(ra);
        var updated = Items(after).Single(item => item.GetProperty("id").GetGuid() == notificationId);
        Assert.True(updated.GetProperty("isRead").GetBoolean());

        // Recipient roster must never appear on notification payloads.
        Assert.False(updated.TryGetProperty("recipients", out _));
        Assert.False(updated.TryGetProperty("recipientUserIds", out _));
    }

    [Fact]
    public async Task Notification_list_supports_pagination_and_never_leaks_other_users_rows()
    {
        var studentId = await CreateStudentInSectionAsync(DevelopmentSeedIds.SectionId(1));
        var student = await ClientForAsync(studentId);
        for (var i = 0; i < 3; i++)
        {
            var send = await student.PostAsJsonAsync(
                $"/api/v1/conversations/{DevelopmentSeedIds.DirectConversationId}/messages",
                new { body = $"Page message {i}" });
            // Student may not be a member of the seeded direct conversation.
            if (send.StatusCode == HttpStatusCode.Forbidden || send.StatusCode == HttpStatusCode.NotFound)
            {
                break;
            }
        }

        // Seeded student1 sends multiple messages so RA has multiple notifications.
        var seededStudent = await ClientForAsync(DevelopmentSeedIds.Student1Id);
        for (var i = 0; i < 3; i++)
        {
            var send = await seededStudent.PostAsJsonAsync(
                $"/api/v1/conversations/{DevelopmentSeedIds.DirectConversationId}/messages",
                new { body = $"Paged {i} {Guid.NewGuid():N}" });
            Assert.Equal(HttpStatusCode.Created, send.StatusCode);
        }

        var ra = await ClientForAsync(DevelopmentSeedIds.RaNorthAId);
        using var page1 = await GetNotificationsAsync(ra, page: 1, pageSize: 2);
        Assert.Equal(2, Items(page1).Count);
        Assert.True(page1.RootElement.GetProperty("totalCount").GetInt32() >= 3);
        Assert.Equal(1, page1.RootElement.GetProperty("page").GetInt32());
        Assert.Equal(2, page1.RootElement.GetProperty("pageSize").GetInt32());

        foreach (var item in Items(page1))
        {
            Assert.False(item.TryGetProperty("recipientUserId", out _));
        }

        var studentClient = await ClientForAsync(DevelopmentSeedIds.Student2Id);
        using var otherInbox = await GetNotificationsAsync(studentClient);
        var raIds = Items(page1).Select(i => i.GetProperty("id").GetGuid()).ToHashSet();
        Assert.DoesNotContain(Items(otherInbox), item => raIds.Contains(item.GetProperty("id").GetGuid()));
    }

    [Fact]
    public async Task Push_token_registration_binds_to_current_user_never_echoes_token_and_unlinks_on_delete()
    {
        var student = await ClientForAsync(DevelopmentSeedIds.Student1Id);
        var register = await student.PostAsJsonAsync("/api/v1/devices/push-tokens", new
        {
            platform = "Android",
            token = "fcm-test-token-should-never-be-returned",
            deviceId = "device-student-1"
        });
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);
        var registerBody = await register.Content.ReadAsStringAsync();
        Assert.DoesNotContain("fcm-test-token-should-never-be-returned", registerBody, StringComparison.Ordinal);
        using var registerDoc = JsonDocument.Parse(registerBody);
        Assert.True(registerDoc.RootElement.GetProperty("registered").GetBoolean());
        Assert.False(registerDoc.RootElement.GetProperty("pushDeliveryEnabled").GetBoolean());

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
            var tokens = await db.Set<DevicePushToken>()
                .Where(t => t.UserId == DevelopmentSeedIds.Student1Id && t.IsActive)
                .ToListAsync();
            Assert.Single(tokens);
            Assert.Equal(DevelopmentSeedIds.Student1Id, tokens[0].UserId);
        }

        var other = await ClientForAsync(DevelopmentSeedIds.Student2Id);
        var steal = await other.PostAsJsonAsync("/api/v1/devices/push-tokens", new
        {
            platform = "Android",
            token = "fcm-test-token-should-never-be-returned",
            deviceId = "device-student-1"
        });
        Assert.Equal(HttpStatusCode.OK, steal.StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
            var activeForStudent1 = await db.Set<DevicePushToken>()
                .CountAsync(t => t.UserId == DevelopmentSeedIds.Student1Id && t.IsActive);
            var activeForStudent2 = await db.Set<DevicePushToken>()
                .CountAsync(t => t.UserId == DevelopmentSeedIds.Student2Id && t.IsActive);
            Assert.Equal(0, activeForStudent1);
            Assert.Equal(1, activeForStudent2);
        }

        var unlink = await other.DeleteAsync("/api/v1/devices/push-tokens?deviceId=device-student-1");
        Assert.Equal(HttpStatusCode.NoContent, unlink.StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
            Assert.Equal(0, await db.Set<DevicePushToken>().CountAsync(t => t.IsActive && t.UserId == DevelopmentSeedIds.Student2Id));
        }
    }

    [Fact]
    public async Task Push_outbox_stays_pending_or_skipped_when_provider_disabled_and_payload_has_no_private_content()
    {
        var student = await ClientForAsync(DevelopmentSeedIds.Student1Id);
        var send = await student.PostAsJsonAsync(
            $"/api/v1/conversations/{DevelopmentSeedIds.DirectConversationId}/messages",
            new { body = "Do not push this body or email codes" });
        Assert.Equal(HttpStatusCode.Created, send.StatusCode);
        using var sendDoc = JsonDocument.Parse(await send.Content.ReadAsStringAsync());
        var messageId = sendDoc.RootElement.GetProperty("id").GetGuid();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
        var outbox = await db.Set<NotificationOutboxEntry>()
            .Include(o => o.Notification)
            .Where(o => o.Notification.EntityId == messageId)
            .ToListAsync();
        Assert.NotEmpty(outbox);
        Assert.All(outbox, entry =>
        {
            Assert.True(
                entry.Status is NotificationOutboxStatus.Pending or NotificationOutboxStatus.Skipped);
            Assert.DoesNotContain("Do not push this body", entry.Notification.Body, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Do not push this body", entry.Notification.Title, StringComparison.OrdinalIgnoreCase);
        });
    }

    private async Task<int> CountNotificationsForAsync(Guid userId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
        return await db.Set<InAppNotification>().CountAsync(n => n.RecipientUserId == userId);
    }

    private async Task<Guid> CreateStudentInSectionAsync(Guid sectionId)
    {
        var id = Guid.NewGuid();
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HousingDbContext>();
        var now = DateTimeOffset.UtcNow;
        db.UsersSet.Add(new User
        {
            Id = id,
            UniversityUserId = $"notify-student-{id:N}",
            Email = $"notify-student-{id:N}@example.edu",
            NormalizedEmail = $"notify-student-{id:N}@example.edu",
            DisplayName = "Notify Student",
            Role = UserRole.Student,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now,
            OnboardingCompletedAt = now
        });
        db.HousingAssignmentsSet.Add(new HousingAssignment
        {
            Id = Guid.NewGuid(),
            UserId = id,
            SectionId = sectionId,
            StartsAt = now.AddDays(-1),
            EndsAt = now.AddDays(1),
            Status = AssignmentStatus.Active
        });
        await db.SaveChangesAsync();
        return id;
    }
}

using ItTms.Data;
using ItTms.Models.Common;
using ItTms.Models.Entities;
using ItTms.Models.Enums;
using ItTms.Models.Events;
using ItTms.Models.States;
using ItTms.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ItTms.Tests;

public class TicketWorkflowTests
{
    private static Ticket CreateAssignedInProgressTicket(DateTime? createdAtUtc = null)
    {
        var created = createdAtUtc ?? new DateTime(2026, 12, 14, 2, 0, 0, DateTimeKind.Utc); // Mon 09:00 UTC+7
        var ticket = Ticket.Create(
            "Máy in phòng Kế toán offline",
            "Không in được hóa đơn từ sáng",
            TicketType.Incident,
            TicketImpact.Department,
            TicketUrgency.Medium,
            TicketCategory.Hardware,
            creatorId: 5,
            currentTime: created).Value;

        Assert.Equal(TicketPriority.High, ticket.Priority);
        Assert.True(ticket.Assign(staffId: 3, leaderId: 2).IsSuccess);
        Assert.True(ticket.StartProgress(staffId: 3).IsSuccess);
        return ticket;
    }

    [Fact]
    public void WaitingState_PausesSlaAndExcludesFromOverdue_ThenShiftsDueAtOnResume()
    {
        var ticket = CreateAssignedInProgressTicket();
        var originalDue = ticket.DueAt;

        var holdRes = ticket.HoldForInfo("Chờ user gửi mã AnyDesk", staffId: 3);
        Assert.True(holdRes.IsSuccess);
        Assert.Equal(TicketStatus.Waiting, ticket.StatusId);
        Assert.True(ticket.IsSlaPaused());
        Assert.NotNull(ticket.SlaPausedAt);

        // Even far in the future, Waiting tickets are NOT flagged as overdue
        Assert.False(ticket.IsOverdue(originalDue.AddDays(5)));

        // Simulate 30m paused during business hours, then resume
        ticket.SlaPausedAt = new DateTime(2026, 12, 14, 2, 30, 0, DateTimeKind.Utc); // Mon 09:30 UTC+7
        ticket.ResumeSla(new DateTime(2026, 12, 14, 3, 0, 0, DateTimeKind.Utc));    // Mon 10:00 UTC+7

        Assert.Null(ticket.SlaPausedAt);
        Assert.Equal(30, ticket.TotalPausedMinutes);
        Assert.True(ticket.DueAt > originalDue);
    }

    [Fact]
    public void Resolve_RequiresNonEmptyResolutionNote_AndSucceedsWithCodeAndNote()
    {
        var ticket = CreateAssignedInProgressTicket();

        var failWithoutNote = ticket.Resolve(staffId: 3);
        Assert.True(failWithoutNote.IsFailure);
        Assert.Equal(TicketErrors.ResolutionNoteRequired.Code, failWithoutNote.Error.Code);

        var failEmptyNote = ticket.Resolve(3, ResolutionCode.Fixed, "   ");
        Assert.True(failEmptyNote.IsFailure);
        Assert.Equal(TicketErrors.ResolutionNoteRequired.Code, failEmptyNote.Error.Code);

        var ok = ticket.Resolve(3, ResolutionCode.Fixed, "Khởi động lại Print Spooler và đổi sang cổng TCP/IP.");
        Assert.True(ok.IsSuccess);
        Assert.Equal(TicketStatus.Resolved, ticket.StatusId);
        Assert.Equal(ResolutionCode.Fixed, ticket.ResolutionCode);
        Assert.NotNull(ticket.ResolvedAt);
    }

    [Fact]
    public void Escalate_TransitionsBackToNew_ClearsAssignee_AndEmitsEvent()
    {
        var ticket = CreateAssignedInProgressTicket();

        var failEmpty = ticket.Escalate("", staffId: 3);
        Assert.True(failEmpty.IsFailure);
        Assert.Equal(TicketErrors.EscalationReasonRequired.Code, failEmpty.Error.Code);

        var ok = ticket.Escalate("Cần L2 kiểm tra Event ID 4740 trên Domain Controller.", staffId: 3);
        Assert.True(ok.IsSuccess);
        Assert.Equal(TicketStatus.New, ticket.StatusId);
        Assert.True(ticket.IsEscalated);
        Assert.Null(ticket.AssignedToId);
        Assert.Equal(3, ticket.EscalatedById);
        Assert.Contains(ticket.DomainEvents, e => e is TicketEscalatedEvent);
    }

    [Fact]
    public void UpdateTriage_RecalculatesPriorityAndSla_AndEmitsTriagedEvent()
    {
        var created = new DateTime(2026, 12, 14, 2, 0, 0, DateTimeKind.Utc); // Mon 09:00 UTC+7
        var ticket = Ticket.Create(
            "Lỗi mạng",
            "Không vào được ERP",
            TicketType.Incident,
            TicketImpact.Individual,
            TicketUrgency.Low,
            TicketCategory.Network,
            creatorId: 5,
            currentTime: created).Value;

        Assert.Equal(TicketPriority.Low, ticket.Priority);

        var res = ticket.UpdateTriage(TicketType.Incident, TicketCategory.Network, TicketPriority.Critical, leaderId: 2, now: created.AddMinutes(5));
        Assert.True(res.IsSuccess);
        Assert.Equal(TicketPriority.Critical, ticket.Priority);
        // Critical SLA = 1h from Mon 09:00 UTC+7 => Mon 10:00 UTC+7 (03:00 UTC)
        Assert.Equal(created.AddHours(1), ticket.DueAt);
        Assert.Contains(ticket.DomainEvents, e => e is TicketTriagedEvent);
    }

    [Fact]
    public async Task ProcessAutoCloseAsync_ClosesStaleResolvedTicketsAndLeavesRecentOnes()
    {
        var options = new DbContextOptionsBuilder<ItTmsDbContext>()
            .UseSqlite("DataSource=:memory:")
            .Options;

        await using var db = new ItTmsDbContext(options);
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();

        var statuses = new[]
        {
            TicketStatus.Create(TicketStatus.New, "New", "Mới tạo", "bg-primary", 1),
            TicketStatus.Create(TicketStatus.Assigned, "Assigned", "Đã phân công", "bg-info", 2),
            TicketStatus.Create(TicketStatus.InProgress, "InProgress", "Đang xử lý", "bg-warning", 3),
            TicketStatus.Create(TicketStatus.Waiting, "Waiting", "Chờ phản hồi", "bg-secondary", 4),
            TicketStatus.Create(TicketStatus.Resolved, "Resolved", "Đã giải quyết", "bg-success", 5),
            TicketStatus.Create(TicketStatus.Closed, "Closed", "Đã đóng", "bg-dark", 6),
            TicketStatus.Create(TicketStatus.Rejected, "Rejected", "Đã từ chối", "bg-danger", 7)
        };
        await db.TicketStatuses.AddRangeAsync(statuses);

        var user = User.Create("user1", "u1@test.local", "hash", "User One", UserRole.User).Value;
        var staff = User.Create("staff1", "s1@test.local", "hash", "Staff One", UserRole.Staff).Value;
        await db.Users.AddRangeAsync(user, staff);
        await db.SaveChangesAsync();

        var now = new DateTime(2026, 12, 17, 2, 0, 0, DateTimeKind.Utc);

        var staleTicket = Ticket.Create("Stale resolved", "desc", TicketType.Incident, TicketImpact.Individual, TicketUrgency.Medium, TicketCategory.Software, user.Id, currentTime: now.AddDays(-5)).Value;
        staleTicket.Assign(staff.Id, 1);
        staleTicket.StartProgress(staff.Id);
        staleTicket.Resolve(staff.Id, ResolutionCode.Fixed, "Fixed 4 days ago");
        staleTicket.ResolvedAt = now.AddDays(-4);

        var freshTicket = Ticket.Create("Fresh resolved", "desc", TicketType.Incident, TicketImpact.Individual, TicketUrgency.Medium, TicketCategory.Software, user.Id, currentTime: now.AddDays(-2)).Value;
        freshTicket.Assign(staff.Id, 1);
        freshTicket.StartProgress(staff.Id);
        freshTicket.Resolve(staff.Id, ResolutionCode.Fixed, "Fixed 1 day ago");
        freshTicket.ResolvedAt = now.AddDays(-1);

        await db.Tickets.AddRangeAsync(staleTicket, freshTicket);
        await db.SaveChangesAsync();

        var closedCount = await TicketAutoCloseService.ProcessAutoCloseAsync(db, now, autoCloseDays: 3);

        Assert.Equal(1, closedCount);
        Assert.Equal(TicketStatus.Closed, staleTicket.StatusId);
        Assert.True(staleTicket.AutoClosed);
        Assert.Equal(TicketStatus.Resolved, freshTicket.StatusId);
        Assert.False(freshTicket.AutoClosed);
    }

    [Fact]
    public void Reopen_ClearsResolution_AndMovesToNewWhenStaffInactive()
    {
        var idProp = typeof(User).GetProperty(nameof(User.Id))!;
        var inactiveStaff = User.Create("staff.old", "old@corp.local", "hash1234", "Old Staff", UserRole.Staff, "IT").Value;
        idProp.SetValue(inactiveStaff, 30);
        inactiveStaff.Deactivate(operatingAdminId: 1);

        var creator = User.Create("creator1", "creator1@corp.local", "hash1234", "Creator", UserRole.User, "Sales").Value;
        idProp.SetValue(creator, 50);
        var ticket = Ticket.Create(
            "Không kết nối được VPN",
            "Báo lỗi timeout khi bật VPN",
            TicketType.Incident,
            TicketImpact.Individual,
            TicketUrgency.Medium,
            TicketCategory.Network,
            creatorId: creator.Id,
            currentTime: new DateTime(2026, 12, 14, 2, 0, 0, DateTimeKind.Utc)).Value;

        Assert.True(ticket.Assign(inactiveStaff.Id, leaderId: 2).IsSuccess);
        Assert.True(ticket.StartProgress(inactiveStaff.Id).IsSuccess);
        Assert.True(ticket.Resolve(inactiveStaff.Id, ResolutionCode.Fixed, "Đã cấu hình lại profile").IsSuccess);

        var assignedProp = typeof(Ticket).GetProperty(nameof(Ticket.AssignedTo))!;
        assignedProp.SetValue(ticket, inactiveStaff);
        var creatorProp = typeof(Ticket).GetProperty(nameof(Ticket.Creator))!;
        creatorProp.SetValue(ticket, creator);

        var reopenRes = ticket.Reopen("Vẫn bị rớt mạng VPN sau 10 phút", creator);
        Assert.True(reopenRes.IsSuccess);
        Assert.Null(ticket.ResolvedAt);
        Assert.Null(ticket.ResolutionCode);
        Assert.Null(ticket.ResolutionNote);
        Assert.Null(ticket.AssignedToId);
        Assert.Equal(TicketStatus.New, ticket.StatusId);
    }

    [Fact]
    public void UpdateTriage_RejectsAlreadyResolvedTicket()
    {
        var ticket = CreateAssignedInProgressTicket();
        Assert.True(ticket.Resolve(staffId: 3, ResolutionCode.Fixed, "Xong").IsSuccess);

        var triageRes = ticket.UpdateTriage(
            TicketType.ServiceRequest,
            TicketCategory.Software,
            TicketPriority.Low,
            leaderId: 2);

        Assert.False(triageRes.IsSuccess);
    }
}

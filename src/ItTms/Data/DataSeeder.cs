using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ItTms.Data;

public class DataSeeder : IDataSeeder
{
    private readonly ItTmsDbContext _context;
    private readonly IPasswordHasherService _hasher;
    private readonly ISlaCalculator _slaCalculator;
    private readonly ILogger<DataSeeder> _logger;

    public DataSeeder(
        ItTmsDbContext context,
        IPasswordHasherService hasher,
        ILogger<DataSeeder> logger,
        ISlaCalculator? slaCalculator = null)
    {
        _context = context;
        _hasher = hasher;
        _logger = logger;
        _slaCalculator = slaCalculator ?? BusinessHoursSlaCalculator.Instance;
    }

    public async Task SeedAsync(bool seedSampleData = true, CancellationToken cancellationToken = default)
    {
        await SeedTicketStatusesAsync(cancellationToken);
        if (!seedSampleData)
            return;

        await SeedUsersAsync(cancellationToken);
        await SeedAssetsAsync(cancellationToken);
        await SeedInitialTicketsAsync(cancellationToken);
        await SeedKnowledgeArticlesAsync(cancellationToken);
    }

    private async Task SeedTicketStatusesAsync(CancellationToken cancellationToken)
    {
        if (await _context.TicketStatuses.AnyAsync(cancellationToken))
            return;

        var statuses = new List<TicketStatus>
        {
            TicketStatus.Create(TicketStatus.New, "New", "Mới tạo", "badge bg-primary", 1, "Yêu cầu vừa được gửi lên, chờ phân công"),
            TicketStatus.Create(TicketStatus.Assigned, "Assigned", "Đã phân công", "badge bg-info text-dark", 2, "Trưởng nhóm đã giao cho kỹ thuật viên phụ trách"),
            TicketStatus.Create(TicketStatus.InProgress, "InProgress", "Đang xử lý", "badge bg-warning text-dark", 3, "Kỹ thuật viên đang kiểm tra và khắc phục"),
            TicketStatus.Create(TicketStatus.Waiting, "Waiting", "Chờ phản hồi", "badge bg-secondary", 4, "Tạm dừng đồng hồ SLA chờ người dùng bổ sung thông tin"),
            TicketStatus.Create(TicketStatus.Resolved, "Resolved", "Đã giải quyết", "badge bg-success", 5, "Đã khắc phục xong, chờ người dùng xác nhận"),
            TicketStatus.Create(TicketStatus.Closed, "Closed", "Đã đóng", "badge bg-dark", 6, "Người dùng đã nghiệm thu hoặc hệ thống tự động đóng"),
            TicketStatus.Create(TicketStatus.Rejected, "Rejected", "Đã từ chối", "badge bg-danger", 7, "Yêu cầu không hợp lệ bị từ chối ở hàng đợi tiếp nhận")
        };

        await _context.TicketStatuses.AddRangeAsync(statuses, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("DataSeeder: Đã nạp 7 TicketStatuses.");
    }

    private async Task SeedUsersAsync(CancellationToken cancellationToken)
    {
        if (await _context.Users.AnyAsync(cancellationToken))
            return;

        var users = new List<User>
        {
            User.Create("admin", "admin@ittms.local", _hasher.HashPassword("Admin@123"), "Nguyễn Quốc Huy", UserRole.Admin, "Phòng Công nghệ thông tin", UserStatus.Active).Value,
            User.Create("leader", "leader@ittms.local", _hasher.HashPassword("Leader@123"), "Lê Minh Quân", UserRole.Leader, "Bộ phận IT Helpdesk", UserStatus.Active).Value,
            User.Create("staff1", "staff1@ittms.local", _hasher.HashPassword("Staff@123"), "Phạm Hoàng Nam", UserRole.Staff, "Bộ phận IT Helpdesk", UserStatus.Active).Value,
            User.Create("staff2", "staff2@ittms.local", _hasher.HashPassword("Staff@123"), "Trần Quốc Bảo", UserRole.Staff, "Hỗ trợ ứng dụng nội bộ", UserStatus.Active).Value,
            User.Create("user1", "user1@ittms.local", _hasher.HashPassword("User@123"), "Nguyễn Thị Lan", UserRole.User, "Phòng Kế toán", UserStatus.Active).Value,
            User.Create("user2", "user2@ittms.local", _hasher.HashPassword("User@123"), "Trần Văn Minh", UserRole.User, "Phòng Nhân sự", UserStatus.Active).Value,
            User.Create("deactivated", "deactivated@ittms.local", _hasher.HashPassword("User@123"), "Võ Thành Đạt", UserRole.User, "Phòng Kinh doanh", UserStatus.Inactive).Value,
            User.Create("inactive_user", "inactive_user@ittms.local", _hasher.HashPassword("User@123"), "Lê Thảo Vy", UserRole.User, "Phòng Hành chính", UserStatus.Inactive).Value
        };

        await _context.Users.AddRangeAsync(users, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("DataSeeder: Đã khởi tạo 8 tài khoản nhân sự.");
    }

    private async Task SeedAssetsAsync(CancellationToken cancellationToken)
    {
        if (await _context.Assets.AnyAsync(cancellationToken))
            return;

        var user1 = await _context.Users.FirstOrDefaultAsync(u => u.Username == "user1", cancellationToken);
        var user2 = await _context.Users.FirstOrDefaultAsync(u => u.Username == "user2", cancellationToken);
        var staff1 = await _context.Users.FirstOrDefaultAsync(u => u.Username == "staff1", cancellationToken);

        var assets = new List<Asset>
        {
            Asset.Create("LAP-ACC-01", "Dell Latitude 5440", "ACC-LAN-LT01", AssetType.Laptop, "Tầng 2 - Phòng Kế toán", AssetStatus.InUse, "192.168.10.24", user1?.Id, isShared: false, "Core i5-1335U, 16GB RAM, SSD 512GB").Value,
            Asset.Create("MON-ACC-01", "Dell UltraSharp U2422H", "MON-ACC-01", AssetType.Monitor, "Tầng 2 - Phòng Kế toán", AssetStatus.InUse, null, user1?.Id, isShared: false, "Màn hình phụ 24 inch USB-C").Value,
            Asset.Create("PC-HR-02", "HP ProDesk 400 G9", "HR-MINH-PC02", AssetType.Desktop, "Tầng 2 - Phòng Nhân sự", AssetStatus.InUse, "192.168.10.38", user2?.Id, isShared: false, "Windows 11 Pro domain lab.local").Value,
            Asset.Create("PRT-ACC-01", "HP LaserJet Pro MFP M428fdw", "PRT-ACC-M428", AssetType.Printer, "Tầng 2 - Góc in Kế toán", AssetStatus.InUse, "192.168.10.50", null, isShared: true, "Máy in mạng dùng chung tầng 2 (Static IP .50)").Value,
            Asset.Create("AP-FL2-01", "UniFi U6 Pro Tầng 2", "AP-FL2-MAIN", AssetType.NetworkDevice, "Trần hành lang Tầng 2", AssetStatus.InUse, "192.168.10.5", null, isShared: true, "SSID Corp-Staff (VLAN 10) & Corp-Guest (VLAN 20)").Value,
            Asset.Create("SW-FL3-01", "Cisco Catalyst 2960-X 24P", "SW-FL3-CORE", AssetType.NetworkDevice, "Phòng Server Tầng 3", AssetStatus.InUse, "192.168.1.12", null, isShared: true, "Switch phân phối tầng 2-3").Value,
            Asset.Create("LAP-IT-01", "Lenovo ThinkPad T14 Gen 4", "IT-NAM-LT01", AssetType.Laptop, "Phòng IT Helpdesk", AssetStatus.InUse, "192.168.20.11", staff1?.Id, isShared: false, "Máy trạm hỗ trợ kỹ thuật L1").Value,
            Asset.Create("LAP-STK-04", "Dell Latitude 5430 (Dự phòng)", "STK-RESERVE-04", AssetType.Laptop, "Kho IT - Tủ A2", AssetStatus.InStock, null, null, isShared: false, "Đã cài sẵn Windows 11 + Office 365, sẵn sàng bàn giao").Value
        };

        await _context.Assets.AddRangeAsync(assets, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("DataSeeder: Đã khởi tạo 8 thiết bị IT.");
    }

    private async Task SeedInitialTicketsAsync(CancellationToken cancellationToken)
    {
        if (await _context.Tickets.AnyAsync(cancellationToken))
            return;

        var leader = await _context.Users.FirstOrDefaultAsync(u => u.Username == "leader", cancellationToken);
        var staff1 = await _context.Users.FirstOrDefaultAsync(u => u.Username == "staff1", cancellationToken);
        var staff2 = await _context.Users.FirstOrDefaultAsync(u => u.Username == "staff2", cancellationToken);
        var user1 = await _context.Users.FirstOrDefaultAsync(u => u.Username == "user1", cancellationToken);
        var user2 = await _context.Users.FirstOrDefaultAsync(u => u.Username == "user2", cancellationToken);

        if (user1 == null || staff1 == null || leader == null) return;

        var laptopAcc = await _context.Assets.FirstOrDefaultAsync(a => a.AssetTag == "LAP-ACC-01", cancellationToken);
        var printerAcc = await _context.Assets.FirstOrDefaultAsync(a => a.AssetTag == "PRT-ACC-01", cancellationToken);
        var pcHr = await _context.Assets.FirstOrDefaultAsync(a => a.AssetTag == "PC-HR-02", cancellationToken);
        var apFl2 = await _context.Assets.FirstOrDefaultAsync(a => a.AssetTag == "AP-FL2-01", cancellationToken);

        var staff2Id = staff2?.Id ?? staff1.Id;
        var user2Id = user2?.Id ?? user1.Id;
        var utcNow = DateTime.UtcNow;

        // 1. New (Service Request - Onboarding)
        var t1 = Ticket.Create(
            "Cấp tài khoản Email M365 và quyền thư mục Kế toán cho nhân viên mới",
            "Nhân viên mới Phạm Thu Hà (bắt đầu từ thứ Hai) cần tạo tài khoản AD, email Microsoft 365 và cấp quyền đọc/ghi vào thư mục chung \\\\fileserver\\KeToan.",
            TicketType.ServiceRequest,
            TicketImpact.Individual,
            TicketUrgency.Medium,
            TicketCategory.Account,
            user1.Id,
            assetId: null,
            location: "Tầng 2 - Phòng Kế toán",
            currentTime: utcNow.AddMinutes(-35),
            slaCalculator: _slaCalculator
        ).Value;

        // 2. Escalated (từ Staff chuyển về hàng đợi Leader L2)
        var t2 = Ticket.Create(
            "Tài khoản AD bị khóa liên tục mỗi sáng sau khi đổi mật khẩu",
            "Chị Lan đăng nhập máy tính hoặc Outlook khoảng 5 phút là báo Account Locked Out, dù đã nhập đúng mật khẩu mới tối qua.",
            TicketType.Incident,
            TicketImpact.Individual,
            TicketUrgency.High,
            TicketCategory.Account,
            user1.Id,
            assetId: laptopAcc?.Id,
            location: "Tầng 2 - Phòng Kế toán",
            currentTime: utcNow.AddHours(-3),
            slaCalculator: _slaCalculator
        ).Value;
        t2.Assign(staff1.Id, leader.Id);
        t2.StartProgress(staff1.Id);
        t2.Escalate("Đã xóa Credential Manager trên máy nhưng vẫn tái khóa, cần L2 kiểm tra Event ID 4740 trên Domain Controller.", staff1.Id);

        // 3. Assigned (Chờ staff2 tiếp nhận)
        var t3 = Ticket.Create(
            "Không vào được phần mềm MISA từ máy Nhân sự",
            "Mở MISA AMIS báo không kết nối được máy chủ SQL nội bộ sau khi cập nhật Windows sáng nay.",
            TicketType.Incident,
            TicketImpact.Individual,
            TicketUrgency.High,
            TicketCategory.Software,
            user2Id,
            assetId: pcHr?.Id,
            location: "Tầng 2 - Phòng Nhân sự",
            currentTime: utcNow.AddMinutes(-50),
            slaCalculator: _slaCalculator
        ).Value;
        t3.Assign(staff2Id, leader.Id);

        // 4. InProgress (Mất mạng / Wi-Fi tầng 2)
        var t4 = Ticket.Create(
            "Khu vực Kế toán nhận IP 169.254.x.x không truy cập được mạng nội bộ",
            "Khoảng 5 máy khu vực dãy B tầng 2 bị dấu chấm than vàng trên Wi-Fi Corp-Staff, ping Gateway không phản hồi.",
            TicketType.Incident,
            TicketImpact.Department,
            TicketUrgency.High,
            TicketCategory.Network,
            user1.Id,
            assetId: apFl2?.Id,
            location: "Tầng 2 - Khu vực Kế toán",
            currentTime: utcNow.AddHours(-2),
            slaCalculator: _slaCalculator
        ).Value;
        t4.Assign(staff1.Id, leader.Id);
        t4.StartProgress(staff1.Id);

        // 5. Waiting (Đang tạm dừng đồng hồ SLA chờ User cung cấp mã kết nối từ xa)
        var t5 = Ticket.Create(
            "Cấu hình VPN FortiClient để làm việc từ xa cuối tuần",
            "Cần cài và cấu hình hồ sơ VPN kết nối về văn phòng trên laptop làm việc.",
            TicketType.ServiceRequest,
            TicketImpact.Individual,
            TicketUrgency.Low,
            TicketCategory.Network,
            user2Id,
            assetId: null,
            location: "Làm việc từ xa",
            currentTime: utcNow.AddHours(-5),
            slaCalculator: _slaCalculator
        ).Value;
        t5.Assign(staff2Id, leader.Id);
        t5.StartProgress(staff2Id);
        t5.HoldForInfo("Đang chờ anh Minh gửi mã AnyDesk để kỹ thuật viên kết nối từ xa cài cấu hình.", staff2Id);

        // 6. Resolved (Có ResolutionCode + ResolutionNote chuẩn để sẵn sàng tạo KB)
        var t6 = Ticket.Create(
            "Máy in HP phòng Kế toán báo Offline không nhận lệnh in",
            "Gửi lệnh in hóa đơn nhưng máy in báo Offline, hàng đợi có 4 file đang kẹt.",
            TicketType.Incident,
            TicketImpact.Department,
            TicketUrgency.Medium,
            TicketCategory.Hardware,
            user1.Id,
            assetId: printerAcc?.Id,
            location: "Tầng 2 - Góc in Kế toán",
            currentTime: utcNow.AddHours(-6),
            slaCalculator: _slaCalculator
        ).Value;
        t6.Assign(staff1.Id, leader.Id);
        t6.StartProgress(staff1.Id);
        t6.Resolve(
            staff1.Id,
            ResolutionCode.Fixed,
            "Khởi động lại dịch vụ Print Spooler trên máy chủ in, xóa lệnh kẹt trong C:\\Windows\\System32\\spool\\PRINTERS và cấu hình lại cổng Standard TCP/IP sang IP tĩnh 192.168.10.50 (bỏ WSD port). Đã in thử 2 trang thành công."
        );

        // 7. Closed kèm Feedback 5 sao
        var t7 = Ticket.Create(
            "Outlook báo đầy dung lượng không nhận được email mới",
            "Outlook 365 hiển thị cảnh báo Mailbox full và đồng bộ rất chậm từ đầu tuần.",
            TicketType.Incident,
            TicketImpact.Individual,
            TicketUrgency.Medium,
            TicketCategory.Software,
            user1.Id,
            assetId: laptopAcc?.Id,
            location: "Tầng 2 - Phòng Kế toán",
            currentTime: utcNow.AddDays(-2),
            slaCalculator: _slaCalculator
        ).Value;
        t7.Assign(staff2Id, leader.Id);
        t7.StartProgress(staff2Id);
        t7.Resolve(
            staff2Id,
            ResolutionCode.Fixed,
            "Bật Online Archive trên Exchange cho hộp thư, giới hạn Cached Exchange Mode còn 6 tháng và nén lại file .ost."
        );
        t7.Close(user1.Id);

        await _context.Tickets.AddRangeAsync(new[] { t1, t2, t3, t4, t5, t6, t7 }, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        var feedback = Feedback.Create(
            t7.Id,
            5,
            "Xử lý nhanh, giải thích rõ cách xóa thư cũ để không bị đầy lại."
        ).Value;
        await _context.Feedbacks.AddAsync(feedback, cancellationToken);

        var c1 = Comment.Create(t4.Id, staff1.Id, "Chào chị Lan, mình đang kiểm tra lại lease DHCP trên VLAN 10 và trạng thái kết nối UniFi AP tầng 2.", false).Value;
        var c2 = Comment.Create(t4.Id, staff1.Id, "Ghi chú: nghi ngờ hết dải IP DHCP do thời gian lease đang đặt 7 ngày, kiểm tra lại scope 192.168.10.100-200.", true).Value;
        var c3 = Comment.Create(t5.Id, staff2Id, "Chào anh Minh, anh cài giúp AnyDesk và nhắn mã 9 số tại đây để mình vào hỗ trợ cài VPN nhé.", false).Value;

        await _context.Comments.AddRangeAsync(new[] { c1, c2, c3 }, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("DataSeeder: Đã khởi tạo 7 yêu cầu hỗ trợ ban đầu.");
    }

    private async Task SeedKnowledgeArticlesAsync(CancellationToken cancellationToken)
    {
        if (await _context.KnowledgeArticles.AnyAsync(cancellationToken))
            return;

        var leader = await _context.Users.FirstOrDefaultAsync(u => u.Username == "leader", cancellationToken);
        var staff1 = await _context.Users.FirstOrDefaultAsync(u => u.Username == "staff1", cancellationToken);
        var staff2 = await _context.Users.FirstOrDefaultAsync(u => u.Username == "staff2", cancellationToken);
        if (leader == null || staff1 == null) return;

        var staff2Id = staff2?.Id ?? staff1.Id;

        var articles = new List<KnowledgeArticle>
        {
            KnowledgeArticle.Create(
                "Khắc phục máy in mạng báo Offline hoặc kẹt lệnh in (Print Spooler)",
                "máy in offline kẹt lệnh in print spooler không in được hóa đơn",
                "1. Kiểm tra dây nguồn và dây mạng của máy in có sáng đèn ổn định không.\n2. Nếu in từ máy tính vẫn kẹt hàng đợi: mở hộp thoại Run (Win + R), gõ services.msc.\n3. Tìm dịch vụ Print Spooler, bấm Restart.\n4. Nếu vẫn lỗi, gửi ticket kèm mã máy in (ví dụ PRT-ACC-01) để IT chuyển sang cổng TCP/IP tĩnh.",
                TicketCategory.Hardware,
                KbVisibility.Public,
                staff1.Id
            ).Value,

            KnowledgeArticle.Create(
                "Xử lý nhanh khi máy mất mạng hoặc nhận IP lạ 169.254.x.x (APIPA)",
                "mất mạng chấm than vàng 169.254 apipa wifi không có internet dns",
                "1. Tắt/bật lại Wi-Fi hoặc rút cắm lại dây LAN (kiểm tra đèn cổng mạng).\n2. Mở Command Prompt và chạy lần lượt:\n   ipconfig /release\n   ipconfig /renew\n   ipconfig /flushdns\n3. Chạy ipconfig để kiểm tra xem đã nhận IP dạng 192.168.x.x chưa. Nếu vẫn là 169.254.x.x, hãy báo IT kiểm tra DHCP hoặc cổng switch.",
                TicketCategory.Network,
                KbVisibility.Public,
                staff1.Id
            ).Value,

            KnowledgeArticle.Create(
                "Xử lý Outlook báo đầy dung lượng và đồng bộ chậm (.ost)",
                "outlook đầy dung lượng mailbox full chậm không nhận mail ost",
                "1. Dọn thư mục Deleted Items và Sent Items chứa file đính kèm lớn (>10MB).\n2. Vào File -> Account Settings -> Account Settings -> chọn tài khoản -> Change -> kéo thanh Mail to keep offline về 6 tháng.\n3. Khởi động lại Outlook. Nếu vẫn báo hết dung lượng hộp thư, gửi ticket để IT bật Online Archive.",
                TicketCategory.Software,
                KbVisibility.Public,
                staff2Id
            ).Value,

            KnowledgeArticle.Create(
                "Hướng dẫn cài đặt và kết nối VPN FortiClient làm việc từ xa",
                "vpn forticlient làm việc từ xa remote kết nối nội bộ",
                "1. Tải FortiClient VPN bản cài chính thức từ kho phần mềm nội bộ.\n2. Chọn Configure VPN -> điền Remote Gateway: vpn.company.local, Port: 443.\n3. Đăng nhập bằng tài khoản domain và xác nhận mã MFA trên điện thoại.\nLưu ý: Gửi mã AnyDesk trước nếu cần IT cài đặt lần đầu.",
                TicketCategory.Network,
                KbVisibility.Public,
                staff2Id
            ).Value,

            KnowledgeArticle.Create(
                "[SOP Nội bộ] Truy vết tài khoản AD bị khóa lặp lại (Event ID 4740)",
                "ad active directory locked out event id 4740 khóa tài khoản đổi mật khẩu",
                "1. Mở Event Viewer trên PDC Emulator -> Windows Logs -> Security -> lọc Event ID 4740.\n2. Đọc trường Caller Computer Name để xác định máy trạm hoặc dịch vụ gây sai mật khẩu.\n3. Trên máy trạm đó, kiểm tra:\n   - Windows Credential Manager (xóa token cũ).\n   - Mapped Network Drives hoặc Scheduled Tasks chạy dưới user cũ.\n   - Phiên RDP/Outlook/Wi-Fi doanh nghiệp chưa cập nhật mật khẩu mới.\n4. Mở khóa tài khoản trong ADUC sau khi đã xóa credential cũ.",
                TicketCategory.Account,
                KbVisibility.Internal,
                leader.Id
            ).Value,

            KnowledgeArticle.Create(
                "[SOP Nội bộ] Checklist bàn giao máy tính cho nhân viên mới (Onboarding)",
                "onboarding nhân viên mới bàn giao laptop tạo tài khoản ad m365",
                "1. Kiểm tra Asset Status trong kho (InStock) -> cập nhật AssetTag, gán AssignedUserId và đổi sang InUse.\n2. Tạo User trên Active Directory vào đúng OU phòng ban, gán Security Group truy cập File Share.\n3. Cấp license Microsoft 365, bật MFA.\n4. Join domain lab.local, kiểm tra GPO map ổ đĩa chung và cài máy in phòng ban.",
                TicketCategory.Account,
                KbVisibility.Internal,
                leader.Id
            ).Value
        };

        await _context.KnowledgeArticles.AddRangeAsync(articles, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("DataSeeder: Đã nạp 6 KnowledgeArticles mẫu (4 Public, 2 Internal).");
    }
}

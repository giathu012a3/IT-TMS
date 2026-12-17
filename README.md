# IT-TMS — Internal IT Helpdesk & Ticket Management System

An internal IT support ticketing web application built with **ASP.NET Core MVC (.NET 9)**, **SQLite (EF Core 9)**, and **SignalR**. Designed around real helpdesk operations: ticket triage, technician assignment, SLA monitoring, audit logging, and real-time communication between end users and IT staff.

## Operational Workflow

Each support request follows a strict 7-state lifecycle to prevent skipped handoffs:

`New -> Assigned -> InProgress -> Waiting -> Resolved -> Closed / Rejected`

- **Role-Based Access Control (RBAC):** Separate dashboards and permissions for `Admin`, `Leader`, `Staff`, and `User` (`/Admin`, `/Leader`, `/Staff`, `/User`).
- **Real-Time Support Chat:** Two-way SignalR WebSocket messaging between users and assigned technicians, paired with live toast notifications on assignment or status updates.
- **Audit Trail (`SystemLog`):** Automatically records status transitions and key system events for traceability.
- **Service Feedback:** End users confirm ticket resolution and submit a 1–5 star rating upon closure.

## Quick Start

**Requirements:** [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0) (`9.0.x` or later)

```bash
dotnet restore
dotnet build
dotnet run --project src/ItTms
```

Open `http://localhost:5050` in your browser. The SQLite database (`ittms.db`), categories, and sample accounts are created and seeded automatically on first launch — no external SQL Server setup required.

## Demo Accounts

| Role | Username | Password | Scope |
| :--- | :--- | :--- | :--- |
| Admin | `admin` | `Admin@123` | User management, role assignment, audit log review |
| IT Leader | `leader` | `Leader@123` | Incoming ticket triage, staff assignment, SLA dashboard |
| Technician 1 | `staff1` | `Staff@123` | Personal ticket queue, status updates, user chat |
| Technician 2 | `staff2` | `Staff@123` | Personal ticket queue, software incident support |
| End User 1 | `user1` | `User@123` | Submit tickets, track status, chat, close & rate |
| End User 2 | `user2` | `User@123` | Department employee submitting support requests |

## Project Layout

```text
IT-TMS/
├── ItTms.sln
└── src/ItTms/
    ├── Controllers/   # Role-based flows (Admin, Leader, Staff, Ticket, Auth)
    ├── Models/States/ # 7-state ticket lifecycle rules
    ├── Views/         # Role-specific Razor Views (.cshtml)
    ├── Hubs/          # SignalR real-time chat & notification hub (TicketHub)
    ├── Services/      # PBKDF2 password hashing, logging, notifications
    ├── Filters/       # Claims-based role authorization ([AuthorizeRoles])
    └── Data/          # ItTmsDbContext (EF Core) & DataSeeder
```

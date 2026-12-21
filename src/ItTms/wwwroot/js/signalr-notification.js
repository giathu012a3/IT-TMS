/**
 * signalr-notification.js
 * Hệ thống thông báo nổi + kết nối SignalR và tải thông báo từ máy chủ.
 */
(function () {
    'use strict';

    function escapeHtml(text) {
        if (text === null || text === undefined) return "";
        const div = document.createElement("div");
        div.textContent = text.toString();
        return div.innerHTML;
    }

    function isSafeInternalUrl(url) {
        return typeof url === "string" && /^\/(?!\/)/.test(url.trim());
    }

    window.dismissToastCard = function (card) {
        if (!card || card.classList.contains("is-dismissing")) return;
        card.classList.add("is-dismissing");
        setTimeout(function () {
            if (card.parentNode) {
                card.parentNode.removeChild(card);
            }
        }, 220);
    };

    function bindToastLifecycle(card, durationMs) {
        if (!card || card.dataset.toastBound === "true") return;
        card.dataset.toastBound = "true";

        const closeBtn = card.querySelector(".floating-card-close");
        if (closeBtn) {
            closeBtn.addEventListener("click", function () {
                window.dismissToastCard(card);
            });
        }

        const total = (typeof durationMs === "number" && durationMs > 0) ? durationMs : 5000;
        let remaining = total;
        let startAt = Date.now();
        let timerId = setTimeout(function () { window.dismissToastCard(card); }, remaining);

        card.addEventListener("mouseenter", function () {
            if (timerId) {
                clearTimeout(timerId);
                timerId = null;
                remaining = Math.max(400, remaining - (Date.now() - startAt));
            }
        });

        card.addEventListener("mouseleave", function () {
            if (!timerId && !card.classList.contains("is-dismissing")) {
                startAt = Date.now();
                timerId = setTimeout(function () { window.dismissToastCard(card); }, remaining);
            }
        });
    }

    window.showToastCard = function (type, title, message, durationMs, link) {
        if (typeof type === "object" && type !== null) {
            const opts = type;
            type = opts.type;
            title = opts.title;
            message = opts.message;
            durationMs = opts.durationMs || opts.duration;
            link = opts.link;
        }

        type = (type || "info").toString().toLowerCase();
        const normalizedType = (type === "danger") ? "error" : type;
        const duration = (typeof durationMs === "number" && durationMs > 0) ? durationMs : 5000;

        if (!title) {
            if (normalizedType === "success") title = "Thành công";
            else if (normalizedType === "error") title = "Thông báo lỗi";
            else if (normalizedType === "warning") title = "Lưu ý";
            else title = "Thông báo";
        }

        let iconSymbol = "#info-circle-fill";
        if (normalizedType === "success") iconSymbol = "#check-circle-fill";
        else if (normalizedType === "error") iconSymbol = "#x-circle-fill";
        else if (normalizedType === "warning") iconSymbol = "#exclamation-triangle-fill";
        else if (normalizedType === "info") iconSymbol = "#bell-fill";

        let container = document.getElementById("toast-container");
        if (!container) {
            container = document.createElement("div");
            container.id = "toast-container";
            container.className = "floating-notification-stack";
            document.body.appendChild(container);
        }

        const card = document.createElement("div");
        card.className = `floating-card-box floating-card-${normalizedType}`;
        card.setAttribute("role", "alert");
        card.setAttribute("aria-live", "assertive");

        const safeLink = isSafeInternalUrl(link) ? link.trim() : null;
        const linkHtml = safeLink
            ? `<div class="mt-2"><a href="${escapeHtml(safeLink)}" class="btn btn-sm btn-outline-secondary py-0 px-2 font-monospace" style="font-size: 11.5px;">Xem chi tiết &rarr;</a></div>`
            : "";

        card.innerHTML = `
            <div class="floating-card-inner">
                <div class="floating-card-icon-box">
                    <svg class="bi" width="18" height="18"><use xlink:href="${iconSymbol}"/></svg>
                </div>
                <div class="floating-card-content">
                    <div class="floating-card-title">${escapeHtml(title)}</div>
                    <div class="floating-card-message">${escapeHtml(message || "")}</div>
                    ${linkHtml}
                </div>
                <button type="button" class="floating-card-close" aria-label="Đóng">
                    <svg class="bi" width="14" height="14"><use xlink:href="#x-circle-fill"/></svg>
                </button>
            </div>
            <div class="floating-card-progress">
                <div class="floating-card-progress-bar" style="animation-duration: ${duration}ms;"></div>
            </div>
        `;

        bindToastLifecycle(card, duration);
        container.appendChild(card);
        return card;
    };

    function initExistingToastCards() {
        document.querySelectorAll("#toast-container .floating-card-box").forEach(function (card) {
            bindToastLifecycle(card, 5000);
        });
    }

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", initExistingToastCards);
    } else {
        initExistingToastCards();
    }

    const isAuth = document.body && document.body.dataset && document.body.dataset.authenticated === "true";
    if (!isAuth) return;

    function updateUnreadBadge(count) {
        const badge = document.getElementById("notificationCountBadge");
        if (!badge) return;
        if (count > 0) {
            badge.textContent = count > 99 ? "99+" : count;
            badge.classList.remove("d-none");
        } else {
            badge.classList.add("d-none");
        }
    }

    function renderNotificationItem(notif, prepend) {
        const list = document.getElementById("notificationDropdownList");
        if (!list) return;

        const emptyItem = list.querySelector(".empty-notification-item");
        if (emptyItem) emptyItem.remove();

        const href = isSafeInternalUrl(notif.link) ? notif.link.trim() : "#";
        const readClass = notif.isRead ? "opacity-75" : "fw-semibold";
        const itemHtml = `
            <a class="dropdown-item py-2 px-3 border-bottom ${readClass}" href="${escapeHtml(href)}">
                <div class="small text-muted">${escapeHtml(notif.formattedTime || "Vừa xong")}</div>
                <div class="text-truncate">${escapeHtml(notif.message)}</div>
            </a>`;
        list.insertAdjacentHTML(prepend ? "afterbegin" : "beforeend", itemHtml);
    }

    async function loadRecentNotifications() {
        try {
            const res = await fetch("/Notification/Recent");
            if (!res.ok) return;
            const data = await res.json();
            updateUnreadBadge(data.unreadCount || 0);

            const list = document.getElementById("notificationDropdownList");
            if (list && Array.isArray(data.items) && data.items.length > 0) {
                list.innerHTML = "";
                data.items.forEach(function (n) { renderNotificationItem(n, false); });
            }
        } catch {
            // Bỏ qua lỗi mạng thoáng qua
        }
    }

    document.addEventListener("DOMContentLoaded", function () {
        loadRecentNotifications();

        const markBtn = document.getElementById("btnMarkAllNotifsRead");
        if (markBtn) {
            markBtn.addEventListener("click", async function (e) {
                e.preventDefault();
                e.stopPropagation();
                const tokenInput = document.querySelector("#notifAntiForgeryForm input[name='__RequestVerificationToken']");
                const body = new FormData();
                if (tokenInput) body.append("__RequestVerificationToken", tokenInput.value);

                try {
                    const res = await fetch("/Notification/MarkAllRead", { method: "POST", body: body });
                    if (res.ok) {
                        updateUnreadBadge(0);
                        document.querySelectorAll("#notificationDropdownList .dropdown-item").forEach(function (el) {
                            el.classList.remove("fw-semibold");
                            el.classList.add("opacity-75");
                        });
                    }
                } catch {
                    // Bỏ qua lỗi mạng thoáng qua
                }
            });
        }
    });

    if (typeof signalR === "undefined") return;

    const connection = new signalR.HubConnectionBuilder()
        .withUrl("/hubs/ticket")
        .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
        .configureLogging(signalR.LogLevel.Warning)
        .build();

    connection.on("ReceiveNotification", function (notification) {
        window.showToastCard("info", "Thông báo mới", notification.message, 6000, notification.link);
        renderNotificationItem(notification, true);
    });

    connection.on("UpdateUnreadNotificationCount", function (count) {
        updateUnreadBadge(count);
    });

    connection.on("ForceLogout", function (reason) {
        window.showToastCard("danger", "Phiên đăng nhập kết thúc", reason || "Tài khoản đã bị khóa.", 5000);
        setTimeout(function () {
            window.location.href = "/Auth/Login";
        }, 2000);
    });

    async function startConnection() {
        try {
            await connection.start();
            window.ticketHubConnection = connection;
        } catch {
            setTimeout(startConnection, 5000);
        }
    }

    startConnection();
})();

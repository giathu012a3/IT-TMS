(function () {
    const backdrop = document.getElementById("cmdkBackdrop");
    const trigger = document.getElementById("cmdkTrigger");
    const input = document.getElementById("cmdkInput");
    const list = document.getElementById("cmdkList");

    if (!backdrop || !input || !list) return;

    let lastFocused = null;
    let activeIndex = 0;
    let debounceTimer = null;

    function getRoleCommands() {
        const role = document.body.getAttribute("data-user-role") || "";
        const items = [
            { label: "Tra cứu hướng dẫn tự xử lý", hint: "Hướng dẫn", url: "/KnowledgeBase" }
        ];

        if (role === "User") {
            items.unshift(
                { label: "Tạo yêu cầu hỗ trợ mới", hint: "Thao tác", url: "/Ticket/Create" },
                { label: "Yêu cầu của tôi", hint: "Danh sách", url: "/Ticket/Index" },
                { label: "Tổng quan cá nhân", hint: "Trang chính", url: "/Ticket/Dashboard" }
            );
        } else if (role === "Staff") {
            items.unshift(
                { label: "Việc đang được giao", hint: "Hàng đợi", url: "/Staff/Assigned" },
                { label: "Tổng quan kỹ thuật viên", hint: "Trang chính", url: "/Staff/Dashboard" },
                { label: "Lịch sử đã xử lý", hint: "Lưu trữ", url: "/Staff/History" },
                { label: "Danh sách thiết bị", hint: "Tài sản", url: "/Asset" },
                { label: "Viết bài hướng dẫn mới", hint: "Hướng dẫn", url: "/KnowledgeBase/Create" }
            );
        } else if (role === "Leader") {
            items.unshift(
                { label: "Hàng đợi chờ phân công", hint: "Điều phối", url: "/Leader/NewQueue" },
                { label: "Tổng quan nhóm IT", hint: "Trang chính", url: "/Leader/Dashboard" },
                { label: "Tất cả yêu cầu", hint: "Tra cứu", url: "/Leader/Index" },
                { label: "Quản lý thiết bị", hint: "Tài sản", url: "/Asset" },
                { label: "Thêm thiết bị mới", hint: "Tài sản", url: "/Asset/Create" }
            );
        } else if (role === "Admin") {
            items.unshift(
                { label: "Tổng quan hệ thống", hint: "Trang chính", url: "/Admin/Dashboard" },
                { label: "Quản lý người dùng", hint: "Tài khoản", url: "/Admin/Users" },
                { label: "Lịch sử hoạt động", hint: "Kiểm tra", url: "/Admin/Audit" },
                { label: "Quản lý thiết bị", hint: "Tài sản", url: "/Asset" },
                { label: "Hàng đợi điều phối", hint: "Leader", url: "/Leader/NewQueue" }
            );
        }
        return items;
    }

    function openPalette() {
        lastFocused = document.activeElement;
        backdrop.hidden = false;
        input.value = "";
        renderItems(getRoleCommands(), []);
        requestAnimationFrame(() => input.focus());
    }

    function closePalette() {
        backdrop.hidden = true;
        if (lastFocused && typeof lastFocused.focus === "function") {
            lastFocused.focus();
        }
    }

    function renderItems(navItems, kbItems) {
        list.innerHTML = "";
        const allItems = [];

        if (navItems.length > 0) {
            const lbl = document.createElement("div");
            lbl.className = "cmdk-group-label";
            lbl.textContent = "Điều hướng nhanh";
            list.appendChild(lbl);

            navItems.forEach((item) => {
                const btn = createOptionButton(item.label, item.hint, item.url, allItems.length);
                list.appendChild(btn);
                allItems.push(btn);
            });
        }

        if (kbItems.length > 0) {
            const lbl = document.createElement("div");
            lbl.className = "cmdk-group-label";
            lbl.textContent = "Bài hướng dẫn phù hợp";
            list.appendChild(lbl);

            kbItems.forEach((kb) => {
                const btn = createOptionButton(kb.title, kb.category, "/KnowledgeBase/Details/" + kb.id, allItems.length);
                list.appendChild(btn);
                allItems.push(btn);
            });
        }

        if (allItems.length === 0) {
            const empty = document.createElement("div");
            empty.className = "p-3 text-center text-muted small";
            empty.textContent = "Không tìm thấy mục phù hợp.";
            list.appendChild(empty);
        } else {
            setActive(0);
        }
    }

    function createOptionButton(label, hint, url, idx) {
        const btn = document.createElement("button");
        btn.type = "button";
        btn.className = "cmdk-item";
        btn.setAttribute("role", "option");
        btn.id = "cmdk-opt-" + idx;
        btn.dataset.url = url;

        const left = document.createElement("span");
        left.textContent = label;
        const right = document.createElement("span");
        right.className = "cmdk-kbd";
        right.textContent = hint;

        btn.appendChild(left);
        btn.appendChild(right);
        btn.addEventListener("click", () => {
            window.location.href = url;
        });
        return btn;
    }

    function setActive(index) {
        const options = list.querySelectorAll(".cmdk-item");
        if (options.length === 0) return;
        activeIndex = (index + options.length) % options.length;
        options.forEach((el, i) => {
            const isSel = i === activeIndex;
            el.classList.toggle("is-active", isSel);
            el.setAttribute("aria-selected", isSel ? "true" : "false");
            if (isSel) {
                input.setAttribute("aria-activedescendant", el.id);
                el.scrollIntoView({ block: "nearest" });
            }
        });
    }

    if (trigger) {
        trigger.addEventListener("click", openPalette);
    }

    backdrop.addEventListener("click", (e) => {
        if (e.target === backdrop) closePalette();
    });

    document.addEventListener("keydown", (e) => {
        if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "k") {
            e.preventDefault();
            if (backdrop.hidden) openPalette();
            else closePalette();
            return;
        }
        if (!backdrop.hidden && e.key === "Escape") {
            e.preventDefault();
            closePalette();
        }
    });

    input.addEventListener("keydown", (e) => {
        const options = list.querySelectorAll(".cmdk-item");
        if (e.key === "ArrowDown") {
            e.preventDefault();
            setActive(activeIndex + 1);
        } else if (e.key === "ArrowUp") {
            e.preventDefault();
            setActive(activeIndex - 1);
        } else if (e.key === "Enter") {
            e.preventDefault();
            const current = options[activeIndex];
            if (current && current.dataset.url) {
                window.location.href = current.dataset.url;
            }
        }
    });

    input.addEventListener("input", () => {
        const q = input.value.trim().toLowerCase();
        const filteredNav = getRoleCommands().filter((item) =>
            !q || item.label.toLowerCase().includes(q) || item.hint.toLowerCase().includes(q));

        clearTimeout(debounceTimer);
        if (q.length < 2) {
            renderItems(filteredNav, []);
            return;
        }

        debounceTimer = setTimeout(async () => {
            try {
                const res = await fetch("/KnowledgeBase/Suggest?q=" + encodeURIComponent(q));
                const kbItems = res.ok ? await res.json() : [];
                renderItems(filteredNav, kbItems);
            } catch {
                renderItems(filteredNav, []);
            }
        }, 180);
    });
})();

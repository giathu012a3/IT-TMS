document.addEventListener("DOMContentLoaded", function () {
    const typeInput = document.getElementById("ticketTypeSelect");
    const impactInput = document.getElementById("ticketImpactSelect");
    const urgencyInput = document.getElementById("ticketUrgencySelect");

    const priorityBadge = document.getElementById("slaPriorityBadge");
    const expectationText = document.getElementById("slaExpectationText");

    const titleInput = document.getElementById("ticketTitleInput");
    const kbBox = document.getElementById("kbSuggestBox");
    const kbList = document.getElementById("kbSuggestList");

    const expectationMap = {
        Critical: "Ưu tiên xử lý ngay cho sự cố ảnh hưởng toàn công ty.",
        High: "Ưu tiên cao trong giờ làm việc T2–T6 (08:00–17:30).",
        Medium: "Xử lý theo thứ tự thông thường trong giờ làm việc T2–T6.",
        Low: "Xử lý theo kế hoạch hỗ trợ định kỳ trong giờ làm việc."
    };

    async function refreshSlaPreview() {
        if (!typeInput || !impactInput || !urgencyInput) return;

        const url = `/Ticket/PreviewSla?type=${encodeURIComponent(typeInput.value)}&impact=${encodeURIComponent(impactInput.value)}&urgency=${encodeURIComponent(urgencyInput.value)}`;
        try {
            const response = await fetch(url);
            if (!response.ok) return;
            const data = await response.json();

            if (priorityBadge) {
                priorityBadge.textContent = data.priorityLabel;
                priorityBadge.className = "badge " + (
                    data.priority === "Critical" ? "bg-danger" :
                    data.priority === "High" ? "bg-warning" :
                    data.priority === "Medium" ? "bg-primary" : "bg-secondary-subtle"
                );
            }
            if (expectationText && expectationMap[data.priority]) {
                expectationText.textContent = expectationMap[data.priority];
            }
        } catch {
            // Keep last displayed state on transient network error
        }
    }

    function wireSegmentedGroups() {
        document.querySelectorAll("[data-seg-group]").forEach((group) => {
            const targetId = group.getAttribute("data-seg-group");
            const hiddenInput = targetId ? document.getElementById(targetId) : null;
            const options = Array.from(group.querySelectorAll(".seg-option"));
            if (!hiddenInput || options.length === 0) return;

            function selectOption(opt, moveFocus) {
                const val = opt.getAttribute("data-value");
                if (val === null) return;
                hiddenInput.value = val;

                options.forEach((btn) => {
                    const active = btn === opt;
                    btn.classList.toggle("is-active", active);
                    btn.setAttribute("aria-checked", active ? "true" : "false");
                    btn.setAttribute("tabindex", active ? "0" : "-1");
                });

                if (moveFocus) opt.focus();
                refreshSlaPreview();
            }

            options.forEach((opt, idx) => {
                opt.addEventListener("click", () => selectOption(opt, false));
                opt.addEventListener("keydown", (e) => {
                    if (e.key === "ArrowRight" || e.key === "ArrowDown") {
                        e.preventDefault();
                        selectOption(options[(idx + 1) % options.length], true);
                    } else if (e.key === "ArrowLeft" || e.key === "ArrowUp") {
                        e.preventDefault();
                        selectOption(options[(idx - 1 + options.length) % options.length], true);
                    }
                });
            });
        });
    }

    if (typeInput && impactInput && urgencyInput) {
        wireSegmentedGroups();
        refreshSlaPreview();
    }

    let kbTimer = null;
    if (titleInput && kbBox && kbList) {
        titleInput.addEventListener("input", function () {
            const q = titleInput.value.trim();
            clearTimeout(kbTimer);
            if (q.length < 3) {
                kbBox.classList.add("d-none");
                kbList.innerHTML = "";
                return;
            }

            kbTimer = setTimeout(async () => {
                try {
                    const res = await fetch("/KnowledgeBase/Suggest?q=" + encodeURIComponent(q));
                    if (!res.ok) return;
                    const items = await res.json();
                    if (!Array.isArray(items) || items.length === 0) {
                        kbBox.classList.add("d-none");
                        kbList.innerHTML = "";
                        return;
                    }

                    kbList.innerHTML = "";
                    items.forEach((item) => {
                        const a = document.createElement("a");
                        a.href = "/KnowledgeBase/Details/" + item.id;
                        a.target = "_blank";
                        a.rel = "noopener";
                        a.className = "kb-suggest-item";

                        const left = document.createElement("div");
                        const titleEl = document.createElement("div");
                        titleEl.className = "fw-semibold small";
                        titleEl.textContent = item.title;
                        const snipEl = document.createElement("div");
                        snipEl.className = "text-muted";
                        snipEl.style.fontSize = "12px";
                        snipEl.textContent = item.snippet;
                        left.appendChild(titleEl);
                        left.appendChild(snipEl);

                        const badge = document.createElement("span");
                        badge.className = "badge bg-secondary-subtle flex-shrink-0";
                        badge.textContent = "Xem hướng dẫn";

                        a.appendChild(left);
                        a.appendChild(badge);
                        kbList.appendChild(a);
                    });

                    kbBox.classList.remove("d-none");
                } catch {
                    kbBox.classList.add("d-none");
                }
            }, 260);
        });
    }
});

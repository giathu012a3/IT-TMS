/**
 * IT-TMS Core Client Scripts
 * Theme toggle (Light/Dark mode) & Tooltips
 */
document.addEventListener("DOMContentLoaded", function () {
    const btnThemeToggle = document.getElementById("btnThemeToggle");
    const themeIconUse = document.querySelector("#themeIcon use");

    function applyTheme(theme) {
        document.documentElement.setAttribute("data-bs-theme", theme);
        localStorage.setItem("it-tms-theme", theme);

        if (themeIconUse) {
            themeIconUse.setAttribute("xlink:href", theme === "dark" ? "#sun-fill" : "#moon-fill");
        }
    }

    const currentTheme = localStorage.getItem("it-tms-theme") ||
        (window.matchMedia("(prefers-color-scheme: dark)").matches ? "dark" : "light");
    applyTheme(currentTheme);

    if (btnThemeToggle) {
        btnThemeToggle.addEventListener("click", function () {
            const activeTheme = document.documentElement.getAttribute("data-bs-theme");
            const newTheme = activeTheme === "dark" ? "light" : "dark";
            applyTheme(newTheme);
        });
    }

    const tooltipTriggerList = document.querySelectorAll('[data-bs-toggle="tooltip"]');
    tooltipTriggerList.forEach(function (tooltipTriggerEl) {
        if (window.bootstrap && bootstrap.Tooltip) {
            new bootstrap.Tooltip(tooltipTriggerEl);
        }
    });
});

document.addEventListener("click", event => {
    for (const menu of document.querySelectorAll("details.profile-menu[open]")) {
        if (!menu.contains(event.target) || event.target.closest("[data-profile-signout]")) menu.open = false;
    }
});

document.addEventListener("keydown", event => {
    if (event.key !== "Escape") return;
    const menu = document.querySelector("details.profile-menu[open]");
    if (!menu) return;
    menu.open = false;
    menu.querySelector("summary").focus();
    event.preventDefault();
});

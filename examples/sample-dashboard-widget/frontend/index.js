const { React } = window.__AXIA_HOST__;
const h = React.createElement;

function AnnouncementsPage() {
  return h(
    "div",
    { className: "page" },
    h("div", { className: "page__header" }, h("h2", { className: "page__title" }, "System Announcements (Frontend-Only Module)")),
    h(
      "div",
      { className: "card" },
      h("p", null, "This page is served dynamically from a frontend-only .axia-pkg module without any backend DLL."),
      h("p", { className: "text-muted" }, "Module ID: sample.dashboard-motd v1.0.0")
    )
  );
}

export default {
  id: "sample.dashboard-motd",
  navItems: [
    {
      groupId: "system",
      path: "/announcements",
      label: "Announcements",
      icon: "◈",
      permission: "mod.sample.dashboard-motd.read",
    },
  ],
  routes: [
    {
      path: "/announcements",
      permission: "mod.sample.dashboard-motd.read",
      component: AnnouncementsPage,
    },
  ],
};

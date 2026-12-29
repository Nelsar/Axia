const host = window.__AXIA_HOST__;
const { React, requestPluginApi } = host;
const h = React.createElement;

function HrNotesPage() {
  const [items, setItems] = React.useState([]);
  const [error, setError] = React.useState(null);

  React.useEffect(() => {
    requestPluginApi("sample.hr-notes", "/notes")
      .then(setItems)
      .catch((err) => setError(err?.message ?? "Failed to load HR notes"));
  }, []);

  return h(
    "div",
    { className: "page" },
    h("div", { className: "page__header" }, h("h2", { className: "page__title" }, "HR Notes (Plugin)")),
    error !== null && h("div", { className: "alert alert--error" }, error),
    h(
      "div",
      { className: "card" },
      items.length === 0
        ? h("span", { className: "text-muted" }, "No Employee ID records yet.")
        : h(
            "ul",
            null,
            items.map((item) =>
              h("li", { key: item.userId }, `${item.name}: Employee ID = ${item.employeeID}`)
            )
          )
    )
  );
}

function UsersWithHrBanner({ OriginalPage }) {
  return h(
    React.Fragment,
    null,
    h("div", { className: "alert alert--info", style: { marginBottom: "12px" } }, "HR Notes module active (Employee ID tracking enabled)."),
    h(OriginalPage)
  );
}

export default {
  id: "sample.hr-notes",
  navItems: [
    {
      groupId: "directory",
      path: "/hr-notes",
      label: "HR Notes",
      icon: "⇄",
      permission: "mod.sample.hr-notes.view",
    },
  ],
  routes: [
    {
      path: "/hr-notes",
      permission: "mod.sample.hr-notes.view",
      component: HrNotesPage,
    },
  ],
  pageOverrides: {
    "/users": {
      priority: 100,
      component: UsersWithHrBanner,
    },
  },
  slots: {
    "users.form.fields": [
      {
        id: "sample-hr-employee-id",
        order: 50,
        render: ({ extraAttributes, onExtraChange }) =>
          h(
            "div",
            { className: "form-row" },
            h("label", { className: "form-row__label" }, "Employee ID"),
            h("input", {
              type: "text",
              value: extraAttributes.employeeID ?? "",
              onChange: (e) => onExtraChange("employeeID", e.target.value),
            })
          ),
      },
    ],
  },
};

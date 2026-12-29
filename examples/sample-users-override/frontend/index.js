const { React, requestPluginApi } = window.__AXIA_HOST__;
const h = React.createElement;

function CustomUsersPage({ OriginalPage }) {
  const [showOriginal, setShowOriginal] = React.useState(false);
  const [summary, setSummary] = React.useState(null);

  React.useEffect(() => {
    requestPluginApi("sample.users-compact", "/summary")
      .then(setSummary)
      .catch(() => setSummary(null));
  }, []);

  if (showOriginal) {
    return h(
      React.Fragment,
      null,
      h(
        "div",
        { className: "alert alert--info", style: { marginBottom: "12px", display: "flex", justifyContent: "space-between", alignItems: "center" } },
        h("span", null, "Showing built-in Users page"),
        h("button", { type: "button", className: "btn", onClick: () => setShowOriginal(false) }, "Switch to Custom Override")
      ),
      h(OriginalPage)
    );
  }

  return h(
    "div",
    { className: "page" },
    h(
      "div",
      { className: "page__header" },
      h("h2", { className: "page__title" }, "Custom Users View (Full Page Override)"),
      h(
        "button",
        { type: "button", className: "btn", onClick: () => setShowOriginal(true) },
        "Show Original Page"
      )
    ),
    h(
      "div",
      { className: "card" },
      h("p", null, "This screen completely replaces /users with priority 200 via sample.users-compact."),
      summary !== null &&
        h(
          "ul",
          null,
          summary.items.map((u) => h("li", { key: u.id }, `${u.name} (${u.email || "no-email"}) — ${u.role}`))
        )
    )
  );
}

export default {
  id: "sample.users-compact",
  pageOverrides: {
    "/users": {
      priority: 200,
      component: CustomUsersPage,
    },
  },
};

const { React, requestPluginApi } = window.__AXIA_HOST__;
const h = React.createElement;

const SAMPLE_LDIF = `dn: ou=Imported,dc=example,dc=org
objectClass: top
objectClass: organizationalUnit
ou: Imported

dn: uid=j.doe,ou=Imported,dc=example,dc=org
objectClass: top
objectClass: person
objectClass: organizationalPerson
objectClass: inetOrgPerson
cn: Jane Doe
sn: Doe
uid: j.doe
mail: j.doe@example.org`;

function LdifImportPage() {
  const [ldifContent, setLdifContent] = React.useState("");
  const [dialect, setDialect] = React.useState("0");
  const [conflictMode, setConflictMode] = React.useState("0");
  const [busy, setBusy] = React.useState(false);
  const [error, setError] = React.useState(null);
  const [result, setResult] = React.useState(null);

  const onFileChange = (event) => {
    const file = event.target.files && event.target.files[0];
    if (!file) return;
    const reader = new FileReader();
    reader.onload = () => {
      if (typeof reader.result === "string") setLdifContent(reader.result);
    };
    reader.readAsText(file);
  };

  const run = async (dryRun) => {
    setBusy(true);
    setError(null);
    try {
      const data = await requestPluginApi("axia.ldif-import", "/import", "POST", {
        ldifContent,
        dialect: Number(dialect),
        conflictMode: Number(conflictMode),
        dryRun,
      });
      setResult(data);
    } catch (err) {
      setError(err?.message ?? "LDIF import failed");
    } finally {
      setBusy(false);
    }
  };

  return h(
    "div",
    { className: "page" },
    h(
      "div",
      { className: "page__header" },
      h(
        "div",
        null,
        h("h2", { className: "page__title" }, "LDIF Import"),
        h("div", { className: "page__hint" }, "Active Directory, OpenLDAP, Novell eDirectory & LDAPv3 (RFC 2849)")
      )
    ),
    error !== null && h("div", { className: "alert alert--error" }, error),
    h(
      "div",
      { className: "card", style: { marginBottom: "16px" } },
      h(
        "div",
        { className: "card__pad form-grid" },
        h(
          "div",
          { style: { display: "grid", gridTemplateColumns: "1fr 1fr", gap: "12px" } },
          h(
            "div",
            { className: "form-row" },
            h("label", { className: "form-label" }, "Directory Dialect"),
            h(
              "select",
              { value: dialect, onChange: (e) => setDialect(e.target.value) },
              h("option", { value: "0" }, "Auto-detect (RootDSE)"),
              h("option", { value: "1" }, "Active Directory"),
              h("option", { value: "2" }, "OpenLDAP"),
              h("option", { value: "3" }, "Novell / NetIQ eDirectory"),
              h("option", { value: "4" }, "Generic LDAPv3")
            )
          ),
          h(
            "div",
            { className: "form-row" },
            h("label", { className: "form-label" }, "Existing Entry Policy"),
            h(
              "select",
              { value: conflictMode, onChange: (e) => setConflictMode(e.target.value) },
              h("option", { value: "0" }, "Skip existing"),
              h("option", { value: "1" }, "Fail on existing"),
              h("option", { value: "2" }, "Update existing")
            )
          )
        ),
        h(
          "div",
          { className: "form-row" },
          h("label", { className: "form-label" }, "LDIF File (.ldif)"),
          h("input", { type: "file", accept: ".ldif,.txt", onChange: onFileChange })
        ),
        h(
          "div",
          { className: "form-row" },
          h("label", { className: "form-label" }, "LDIF Content"),
          h("textarea", {
            rows: 10,
            style: { fontFamily: "var(--font-mono, monospace)", width: "100%" },
            value: ldifContent,
            placeholder: SAMPLE_LDIF,
            onChange: (e) => setLdifContent(e.target.value),
          })
        ),
        h(
          "div",
          { className: "form-actions", style: { justifyContent: "flex-start" } },
          h(
            "button",
            {
              type: "button",
              className: "btn",
              disabled: busy || ldifContent.trim() === "",
              onClick: () => void run(true),
            },
            "Preview (Dry Run)"
          ),
          h(
            "button",
            {
              type: "button",
              className: "btn btn--primary",
              disabled: busy || ldifContent.trim() === "",
              onClick: () => void run(false),
            },
            busy ? "Importing..." : "Import LDIF"
          ),
          h(
            "button",
            {
              type: "button",
              className: "btn",
              disabled: busy,
              onClick: () => setLdifContent(SAMPLE_LDIF),
            },
            "Load Sample"
          )
        )
      )
    ),
    result !== null &&
      h(
        "div",
        { className: "card" },
        h(
          "div",
          { className: "card__header" },
          h("strong", null, result.dryRun ? "Dry Run Summary" : "Import Summary"),
          h(
            "span",
            { className: "text-muted" },
            `Dialect: ${result.detectedDialect} · Total: ${result.totalRecords} · Created: ${result.createdCount} · Updated: ${result.updatedCount} · Deleted: ${result.deletedCount} · Skipped: ${result.skippedCount} · Failed: ${result.failedCount}`
          )
        ),
        h(
          "div",
          { className: "table-wrap" },
          h(
            "table",
            { className: "data-table" },
            h(
              "thead",
              null,
              h("tr", null, h("th", null, "DN"), h("th", null, "Op"), h("th", null, "Status"), h("th", null, "Message"))
            ),
            h(
              "tbody",
              null,
              result.results.map((r, i) =>
                h(
                  "tr",
                  { key: `${r.dn}-${i}` },
                  h("td", { className: "cell-mono" }, r.dn),
                  h("td", null, r.operation),
                  h("td", null, r.status),
                  h("td", null, r.message ?? "")
                )
              )
            )
          )
        )
      )
  );
}

export default {
  id: "axia.ldif-import",
  navItems: [
    {
      groupId: "directory",
      path: "/ldif-import",
      label: "LDIF Import",
      icon: "⇪",
      permission: "mod.axia.ldif-import.execute",
    },
  ],
  routes: [
    {
      path: "/ldif-import",
      permission: "mod.axia.ldif-import.execute",
      component: LdifImportPage,
    },
  ],
};

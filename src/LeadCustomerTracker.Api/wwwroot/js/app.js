$(function () {
    const state = {
        activeTab: "dashboard",
        leads: [],
        customers: [],
        deals: [],
        activities: [],
        connectorLogs: []
    };

    const tabMetadata = {
        dashboard: { title: "Executive Dashboard", subtitle: "Real-time leads, customer accounts, deals pipeline & CRM integration status" },
        leads: { title: "Leads Management", subtitle: "Capture, qualify, filter, and convert inbound leads without page reloads" },
        customers: { title: "Customer Accounts", subtitle: "Active CRM accounts synced with external enterprise systems" },
        deals: { title: "Deals Pipeline", subtitle: "Track opportunities, probabilities, and stage progression" },
        activities: { title: "Activity Timeline", subtitle: "Calls, emails, meetings, and automated connector sync logs" },
        connectors: { title: "Connectors & Accelerators", subtitle: "SOAP 1.1 XML and signed JSON Webhook integration hub" }
    };

    function escapeHtml(text) {
        if (text === null || text === undefined) return "";
        return String(text)
            .replace(/&/g, "&amp;")
            .replace(/</g, "&lt;")
            .replace(/>/g, "&gt;")
            .replace(/"/g, "&quot;")
            .replace(/'/g, "&#39;");
    }

    function formatCurrency(val) {
        return "$" + Number(val || 0).toLocaleString("en-US", { maximumFractionDigits: 0 });
    }

    function formatDate(iso) {
        if (!iso) return "—";
        const d = new Date(iso);
        return isNaN(d.getTime()) ? "—" : d.toLocaleDateString();
    }

    function showToast(message, type = "success") {
        const $toast = $("<div>")
            .addClass("toast " + (type === "error" ? "toast-error" : "toast-success"))
            .text(message);
        $("#toast-container").append($toast);
        setTimeout(() => $toast.fadeOut(300, () => $toast.remove()), 3200);
    }

    function parseAjaxError(xhr) {
        if (xhr.responseJSON) {
            if (xhr.responseJSON.detail) return xhr.responseJSON.detail;
            if (xhr.responseJSON.title) return xhr.responseJSON.title;
            if (xhr.responseJSON.errors) {
                return Object.values(xhr.responseJSON.errors).flat().join(" ");
            }
        }
        return xhr.statusText || "Request failed";
    }

    function switchTab(tab) {
        state.activeTab = tab;
        $(".nav-item").removeClass("active");
        $(`.nav-item[data-tab="${tab}"]`).addClass("active");
        $(".tab-panel").removeClass("active");
        $(`#tab-${tab}`).addClass("active");

        const meta = tabMetadata[tab];
        if (meta) {
            $("#page-title").text(meta.title);
            $("#page-subtitle").text(meta.subtitle);
        }

        if (tab === "dashboard") loadDashboard();
        if (tab === "leads") loadLeads();
        if (tab === "customers") loadCustomers();
        if (tab === "deals") loadDeals();
        if (tab === "activities") loadActivities();
        if (tab === "connectors") loadConnectorsTab();
    }

    // Navigation bindings
    $(".nav-item").on("click", function () {
        switchTab($(this).data("tab"));
    });

    $("[data-jump-tab]").on("click", function () {
        switchTab($(this).data("jump-tab"));
    });

    $("#btn-refresh-all").on("click", function () {
        switchTab(state.activeTab);
        showToast("Data refreshed");
    });

    // Modal open/close helpers
    function openModal(id) { $(`#${id}`).removeClass("hidden"); }
    function closeModal(id) { $(`#${id}`).addClass("hidden"); }

    $("[data-close-modal]").on("click", function () {
        closeModal($(this).data("close-modal"));
    });

    // ================= DASHBOARD =================
    function loadDashboard() {
        $.ajax({
            url: "/api/dashboard/summary",
            method: "GET",
            success: function (data) {
                const kpis = [
                    { label: "Total Leads", value: data.totalLeads, sub: `${data.qualifiedLeads} qualified` },
                    { label: "Conversion Rate", value: `${data.conversionRatePercent}%`, sub: `${data.convertedLeads} converted` },
                    { label: "Customers", value: data.totalCustomers, sub: "Active accounts" },
                    { label: "Open Pipeline", value: formatCurrency(data.pipelineValue), sub: `${data.activeDeals} active deals` },
                    { label: "Closed Won", value: formatCurrency(data.wonRevenue), sub: "Recognized revenue" },
                    { label: "Open Tasks", value: data.openActivities, sub: "Pending activities" }
                ];

                $("#kpi-grid").html(kpis.map(k => `
                    <div class="kpi-card">
                        <div class="kpi-label">${escapeHtml(k.label)}</div>
                        <div class="kpi-value">${escapeHtml(k.value)}</div>
                        <div class="kpi-sub">${escapeHtml(k.sub)}</div>
                    </div>
                `).join(""));

                $("#lead-breakdown-list").html((data.leadStatusBreakdown || []).map(row => `
                    <div class="breakdown-row">
                        <span>${escapeHtml(row.status)}</span>
                        <strong>${row.count}</strong>
                    </div>
                `).join(""));

                $("#deal-breakdown-list").html((data.dealStageBreakdown || []).map(row => `
                    <div class="breakdown-row">
                        <span>${escapeHtml(row.stage)} (${row.count})</span>
                        <strong>${formatCurrency(row.amount)}</strong>
                    </div>
                `).join(""));

                const syncRows = (data.recentSyncs || []).map(s => `
                    <tr>
                        <td><span class="badge badge-info">${escapeHtml(s.connectorType)}</span></td>
                        <td>${escapeHtml(s.targetSystem)}</td>
                        <td>${escapeHtml(s.entityType)} #${s.entityId}</td>
                        <td><span class="badge ${s.status === "Success" ? "badge-success" : "badge-danger"}">${escapeHtml(s.status)}</span></td>
                        <td>${escapeHtml(s.externalReferenceId || "—")}</td>
                        <td>${s.durationMs} ms</td>
                        <td>${formatDate(s.createdAt)}</td>
                    </tr>
                `).join("");
                $("#dashboard-syncs-body").html(syncRows || `<tr><td colspan="7" class="muted">No connector syncs yet.</td></tr>`);
            },
            error: (xhr) => showToast(parseAjaxError(xhr), "error")
        });
    }

    // ================= LEADS =================
    function loadLeads() {
        const params = {
            search: $("#lead-search").val(),
            status: $("#lead-status-filter").val(),
            source: $("#lead-source-filter").val(),
            sort: $("#lead-sort").val()
        };

        $.ajax({
            url: "/api/leads",
            method: "GET",
            data: params,
            success: function (res) {
                state.leads = res.items || [];
                const rows = state.leads.map(lead => {
                    const isConverted = lead.status === "Converted";
                    const statusOptions = ["New", "Contacted", "Qualified", "Converted", "Lost"]
                        .map(s => `<option value="${s}" ${lead.status === s ? "selected" : ""}>${s}</option>`)
                        .join("");

                    return `
                        <tr>
                            <td>
                                <strong>${escapeHtml(lead.fullName)}</strong><br/>
                                <span class="muted">${escapeHtml(lead.email)}</span>
                            </td>
                            <td>
                                ${escapeHtml(lead.company)}<br/>
                                <span class="muted">${escapeHtml(lead.jobTitle || "—")}</span>
                            </td>
                            <td><span class="badge badge-neutral">${escapeHtml(lead.source)}</span></td>
                            <td><strong>${formatCurrency(lead.estimatedValue)}</strong></td>
                            <td>
                                <select class="input input-sm lead-inline-status" data-id="${lead.id}" ${isConverted ? "disabled" : ""}>
                                    ${statusOptions}
                                </select>
                            </td>
                            <td>
                                <div class="actions-cell">
                                    <button class="btn btn-sm btn-secondary btn-edit-lead" data-id="${lead.id}">Edit</button>
                                    ${!isConverted ? `<button class="btn btn-sm btn-primary btn-convert-lead" data-id="${lead.id}">Convert</button>` : `<span class="badge badge-success">Customer #${lead.convertedCustomerId}</span>`}
                                    <button class="btn btn-sm btn-secondary btn-sync-lead" data-id="${lead.id}">Sync</button>
                                    <button class="btn btn-sm btn-danger btn-delete-lead" data-id="${lead.id}">Delete</button>
                                </div>
                            </td>
                        </tr>
                    `;
                }).join("");

                $("#leads-table-body").html(rows || `<tr><td colspan="6" class="muted">No matching leads found.</td></tr>`);
            },
            error: (xhr) => showToast(parseAjaxError(xhr), "error")
        });
    }

    let searchTimer = null;
    $("#lead-search").on("keyup", function () {
        clearTimeout(searchTimer);
        searchTimer = setTimeout(loadLeads, 250);
    });
    $("#lead-status-filter, #lead-source-filter, #lead-sort").on("change", loadLeads);

    function openCreateLeadModal() {
        $("#modal-lead-title").text("New Lead");
        $("#lead-id").val("");
        $("#form-lead")[0].reset();
        $("#lead-value").val(15000);
        openModal("modal-lead");
    }

    $("#btn-quick-new-lead, #btn-open-create-lead").on("click", openCreateLeadModal);

    $(document).on("click", ".btn-edit-lead", function () {
        const id = $(this).data("id");
        const lead = state.leads.find(l => l.id === id);
        if (!lead) return;

        $("#modal-lead-title").text(`Edit Lead #${lead.id}`);
        $("#lead-id").val(lead.id);
        $("#lead-fullname").val(lead.fullName);
        $("#lead-email").val(lead.email);
        $("#lead-company").val(lead.company);
        $("#lead-jobtitle").val(lead.jobTitle || "");
        $("#lead-phone").val(lead.phone || "");
        $("#lead-value").val(lead.estimatedValue);
        $("#lead-source").val(lead.source);
        $("#lead-status").val(lead.status === "Converted" ? "Qualified" : lead.status);
        $("#lead-notes").val(lead.notes || "");
        openModal("modal-lead");
    });

    $("#form-lead").on("submit", function (e) {
        e.preventDefault();
        const id = $("#lead-id").val();
        const payload = {
            fullName: $("#lead-fullname").val(),
            email: $("#lead-email").val(),
            company: $("#lead-company").val(),
            jobTitle: $("#lead-jobtitle").val() || null,
            phone: $("#lead-phone").val() || null,
            estimatedValue: Number($("#lead-value").val() || 0),
            source: $("#lead-source").val(),
            status: $("#lead-status").val(),
            notes: $("#lead-notes").val() || null
        };

        $.ajax({
            url: id ? `/api/leads/${id}` : "/api/leads",
            method: id ? "PUT" : "POST",
            contentType: "application/json",
            data: JSON.stringify(payload),
            success: function () {
                closeModal("modal-lead");
                showToast(id ? "Lead updated" : "Lead created");
                loadLeads();
                if (state.activeTab === "dashboard") loadDashboard();
            },
            error: (xhr) => showToast(parseAjaxError(xhr), "error")
        });
    });

    $(document).on("change", ".lead-inline-status", function () {
        const id = $(this).data("id");
        const status = $(this).val();
        $.ajax({
            url: `/api/leads/${id}/status`,
            method: "PATCH",
            contentType: "application/json",
            data: JSON.stringify({ status }),
            success: function () {
                showToast(`Lead #${id} status set to ${status}`);
                loadLeads();
            },
            error: (xhr) => {
                showToast(parseAjaxError(xhr), "error");
                loadLeads();
            }
        });
    });

    $(document).on("click", ".btn-convert-lead", function () {
        const id = $(this).data("id");
        const lead = state.leads.find(l => l.id === id);
        $("#convert-lead-id").val(id);
        $("#convert-industry").val("");
        $("#convert-tier").val("Standard");
        $("#convert-create-deal").prop("checked", true);
        $("#convert-deal-title").val(lead ? `${lead.company} - CRM License` : "");
        openModal("modal-convert");
    });

    $("#form-convert").on("submit", function (e) {
        e.preventDefault();
        const id = $("#convert-lead-id").val();
        const payload = {
            industry: $("#convert-industry").val() || null,
            tier: $("#convert-tier").val(),
            createInitialDeal: $("#convert-create-deal").is(":checked"),
            dealTitle: $("#convert-deal-title").val() || null
        };

        $.ajax({
            url: `/api/leads/${id}/convert`,
            method: "POST",
            contentType: "application/json",
            data: JSON.stringify(payload),
            success: function (res) {
                closeModal("modal-convert");
                showToast(`Converted! Created Customer #${res.customerId}`);
                loadLeads();
            },
            error: (xhr) => showToast(parseAjaxError(xhr), "error")
        });
    });

    $(document).on("click", ".btn-delete-lead", function () {
        const id = $(this).data("id");
        if (!confirm(`Delete Lead #${id}?`)) return;
        $.ajax({
            url: `/api/leads/${id}`,
            method: "DELETE",
            success: function () {
                showToast("Lead deleted");
                loadLeads();
            },
            error: (xhr) => showToast(parseAjaxError(xhr), "error")
        });
    });

    $(document).on("click", ".btn-sync-lead", function () {
        const id = $(this).data("id");
        triggerSync("Lead", id, "SOAP", "SalesforceConnector", "");
    });

    // ================= CUSTOMERS =================
    function loadCustomers(callback) {
        $.ajax({
            url: "/api/customers",
            method: "GET",
            data: {
                search: $("#customer-search").val(),
                tier: $("#customer-tier-filter").val()
            },
            success: function (res) {
                state.customers = res.items || [];
                const rows = state.customers.map(c => `
                    <tr>
                        <td><strong>${escapeHtml(c.companyName)}</strong><br/><span class="muted">${escapeHtml(c.email)}</span></td>
                        <td>${escapeHtml(c.primaryContactName)}<br/><span class="muted">${escapeHtml(c.phone || "—")}</span></td>
                        <td>${escapeHtml(c.industry || "—")}</td>
                        <td><span class="badge badge-info">${escapeHtml(c.tier)}</span></td>
                        <td>${c.dealCount} (${formatCurrency(c.totalPipelineValue)})</td>
                        <td><code>${escapeHtml(c.externalCrmId || "Not synced")}</code></td>
                        <td>
                            <div class="actions-cell">
                                <button class="btn btn-sm btn-secondary btn-edit-customer" data-id="${c.id}">Edit</button>
                                <button class="btn btn-sm btn-primary btn-sync-customer" data-id="${c.id}">Sync SOAP</button>
                                <button class="btn btn-sm btn-danger btn-delete-customer" data-id="${c.id}">Delete</button>
                            </div>
                        </td>
                    </tr>
                `).join("");
                $("#customers-table-body").html(rows || `<tr><td colspan="7" class="muted">No customers found.</td></tr>`);
                if (typeof callback === "function") callback();
            },
            error: (xhr) => showToast(parseAjaxError(xhr), "error")
        });
    }

    $("#customer-search").on("keyup", () => {
        clearTimeout(searchTimer);
        searchTimer = setTimeout(loadCustomers, 250);
    });
    $("#customer-tier-filter").on("change", () => loadCustomers());

    $("#btn-open-create-customer").on("click", function () {
        $("#modal-customer-title").text("New Customer");
        $("#customer-id").val("");
        $("#form-customer")[0].reset();
        openModal("modal-customer");
    });

    $(document).on("click", ".btn-edit-customer", function () {
        const id = $(this).data("id");
        const c = state.customers.find(x => x.id === id);
        if (!c) return;
        $("#modal-customer-title").text(`Edit Customer #${c.id}`);
        $("#customer-id").val(c.id);
        $("#customer-company").val(c.companyName);
        $("#customer-contact").val(c.primaryContactName);
        $("#customer-email").val(c.email);
        $("#customer-phone").val(c.phone || "");
        $("#customer-industry").val(c.industry || "");
        $("#customer-tier").val(c.tier);
        openModal("modal-customer");
    });

    $("#form-customer").on("submit", function (e) {
        e.preventDefault();
        const id = $("#customer-id").val();
        const payload = {
            companyName: $("#customer-company").val(),
            primaryContactName: $("#customer-contact").val(),
            email: $("#customer-email").val(),
            phone: $("#customer-phone").val() || null,
            industry: $("#customer-industry").val() || null,
            tier: $("#customer-tier").val()
        };

        $.ajax({
            url: id ? `/api/customers/${id}` : "/api/customers",
            method: id ? "PUT" : "POST",
            contentType: "application/json",
            data: JSON.stringify(payload),
            success: function () {
                closeModal("modal-customer");
                showToast(id ? "Customer updated" : "Customer created");
                loadCustomers();
            },
            error: (xhr) => showToast(parseAjaxError(xhr), "error")
        });
    });

    $(document).on("click", ".btn-delete-customer", function () {
        const id = $(this).data("id");
        if (!confirm(`Delete Customer #${id}? Related deals will also be removed.`)) return;
        $.ajax({
            url: `/api/customers/${id}`,
            method: "DELETE",
            success: function () {
                showToast("Customer deleted");
                loadCustomers();
            },
            error: (xhr) => showToast(parseAjaxError(xhr), "error")
        });
    });

    $(document).on("click", ".btn-sync-customer", function () {
        const id = $(this).data("id");
        triggerSync("Customer", id, "SOAP", "SalesforceConnector", "");
    });

    // ================= DEALS =================
    function loadDeals() {
        $.ajax({
            url: "/api/deals",
            method: "GET",
            data: {
                search: $("#deal-search").val(),
                stage: $("#deal-stage-filter").val()
            },
            success: function (res) {
                state.deals = res.items || [];
                const stages = ["Prospecting", "Qualification", "Proposal", "Negotiation", "ClosedWon", "ClosedLost"];
                const rows = state.deals.map(d => {
                    const opts = stages.map(s => `<option value="${s}" ${d.stage === s ? "selected" : ""}>${s}</option>`).join("");
                    return `
                        <tr>
                            <td><strong>${escapeHtml(d.title)}</strong></td>
                            <td>${escapeHtml(d.customerName)}</td>
                            <td><strong>${formatCurrency(d.amount)}</strong></td>
                            <td>${d.probability}%</td>
                            <td>
                                <select class="input input-sm deal-inline-stage" data-id="${d.id}">${opts}</select>
                            </td>
                            <td>${formatDate(d.expectedCloseDate)}</td>
                            <td>
                                <button class="btn btn-sm btn-danger btn-delete-deal" data-id="${d.id}">Delete</button>
                            </td>
                        </tr>
                    `;
                }).join("");
                $("#deals-table-body").html(rows || `<tr><td colspan="7" class="muted">No deals found.</td></tr>`);
            },
            error: (xhr) => showToast(parseAjaxError(xhr), "error")
        });
    }

    $("#deal-search").on("keyup", () => {
        clearTimeout(searchTimer);
        searchTimer = setTimeout(loadDeals, 250);
    });
    $("#deal-stage-filter").on("change", loadDeals);

    $("#btn-open-create-deal").on("click", function () {
        loadCustomers(() => {
            const opts = state.customers.map(c => `<option value="${c.id}">${escapeHtml(c.companyName)}</option>`).join("");
            $("#deal-customer-id").html(opts);
            $("#form-deal")[0].reset();
            $("#deal-amount").val(25000);
            $("#deal-probability").val(40);
            openModal("modal-deal");
        });
    });

    $("#form-deal").on("submit", function (e) {
        e.preventDefault();
        const payload = {
            title: $("#deal-title").val(),
            customerId: Number($("#deal-customer-id").val()),
            stage: $("#deal-stage").val(),
            amount: Number($("#deal-amount").val() || 0),
            probability: Number($("#deal-probability").val() || 0),
            expectedCloseDate: $("#deal-close-date").val() || null,
            notes: $("#deal-notes").val() || null
        };

        $.ajax({
            url: "/api/deals",
            method: "POST",
            contentType: "application/json",
            data: JSON.stringify(payload),
            success: function () {
                closeModal("modal-deal");
                showToast("Deal created");
                loadDeals();
            },
            error: (xhr) => showToast(parseAjaxError(xhr), "error")
        });
    });

    $(document).on("change", ".deal-inline-stage", function () {
        const id = $(this).data("id");
        const stage = $(this).val();
        $.ajax({
            url: `/api/deals/${id}/stage`,
            method: "PATCH",
            contentType: "application/json",
            data: JSON.stringify({ stage }),
            success: function () {
                showToast(`Deal #${id} moved to ${stage}`);
                loadDeals();
            },
            error: (xhr) => showToast(parseAjaxError(xhr), "error")
        });
    });

    $(document).on("click", ".btn-delete-deal", function () {
        const id = $(this).data("id");
        if (!confirm(`Delete Deal #${id}?`)) return;
        $.ajax({
            url: `/api/deals/${id}`,
            method: "DELETE",
            success: function () {
                showToast("Deal deleted");
                loadDeals();
            },
            error: (xhr) => showToast(parseAjaxError(xhr), "error")
        });
    });

    // ================= ACTIVITIES =================
    function loadActivities() {
        $.ajax({
            url: "/api/activities",
            method: "GET",
            data: { type: $("#activity-type-filter").val() },
            success: function (res) {
                state.activities = res.items || [];
                const rows = state.activities.map(a => {
                    const linked = [
                        a.leadName ? `Lead: ${escapeHtml(a.leadName)}` : "",
                        a.customerName ? `Customer: ${escapeHtml(a.customerName)}` : "",
                        a.dealTitle ? `Deal: ${escapeHtml(a.dealTitle)}` : ""
                    ].filter(Boolean).join(" | ");

                    return `
                        <tr>
                            <td><input type="checkbox" class="activity-toggle" data-id="${a.id}" ${a.isCompleted ? "checked" : ""} /></td>
                            <td><span class="badge badge-neutral">${escapeHtml(a.type)}</span></td>
                            <td><strong>${escapeHtml(a.subject)}</strong><br/><span class="muted">${escapeHtml(a.description || "")}</span></td>
                            <td>${linked || "—"}</td>
                            <td>${formatDate(a.createdAt)}</td>
                            <td><button class="btn btn-sm btn-danger btn-delete-activity" data-id="${a.id}">Delete</button></td>
                        </tr>
                    `;
                }).join("");
                $("#activities-table-body").html(rows || `<tr><td colspan="6" class="muted">No activities logged.</td></tr>`);
            },
            error: (xhr) => showToast(parseAjaxError(xhr), "error")
        });
    }

    $("#activity-type-filter").on("change", loadActivities);

    $("#btn-open-create-activity").on("click", function () {
        $.when(
            $.get("/api/leads"),
            $.get("/api/customers")
        ).done(function (leadsRes, customersRes) {
            const leads = leadsRes[0].items || [];
            const customers = customersRes[0].items || [];
            $("#activity-lead-id").html(`<option value="">None</option>` + leads.map(l => `<option value="${l.id}">${escapeHtml(l.fullName)} (${escapeHtml(l.company)})</option>`).join(""));
            $("#activity-customer-id").html(`<option value="">None</option>` + customers.map(c => `<option value="${c.id}">${escapeHtml(c.companyName)}</option>`).join(""));
            $("#form-activity")[0].reset();
            openModal("modal-activity");
        });
    });

    $("#form-activity").on("submit", function (e) {
        e.preventDefault();
        const payload = {
            type: $("#activity-type").val(),
            subject: $("#activity-subject").val(),
            description: $("#activity-description").val() || null,
            leadId: $("#activity-lead-id").val() ? Number($("#activity-lead-id").val()) : null,
            customerId: $("#activity-customer-id").val() ? Number($("#activity-customer-id").val()) : null,
            dealId: null
        };

        $.ajax({
            url: "/api/activities",
            method: "POST",
            contentType: "application/json",
            data: JSON.stringify(payload),
            success: function () {
                closeModal("modal-activity");
                showToast("Activity logged");
                loadActivities();
            },
            error: (xhr) => showToast(parseAjaxError(xhr), "error")
        });
    });

    $(document).on("change", ".activity-toggle", function () {
        const id = $(this).data("id");
        $.ajax({
            url: `/api/activities/${id}/toggle`,
            method: "PATCH",
            success: () => showToast("Activity updated"),
            error: (xhr) => {
                showToast(parseAjaxError(xhr), "error");
                loadActivities();
            }
        });
    });

    $(document).on("click", ".btn-delete-activity", function () {
        const id = $(this).data("id");
        $.ajax({
            url: `/api/activities/${id}`,
            method: "DELETE",
            success: function () {
                showToast("Activity deleted");
                loadActivities();
            },
            error: (xhr) => showToast(parseAjaxError(xhr), "error")
        });
    });

    // ================= CONNECTORS =================
    function loadConnectorsTab() {
        populateSyncEntities();
        loadConnectorLogs();
    }

    function populateSyncEntities() {
        const entityType = $("#sync-entity-type").val();
        const url = entityType === "Lead" ? "/api/leads" : "/api/customers";
        $.get(url, function (res) {
            const items = res.items || [];
            const opts = items.map(x => entityType === "Lead"
                ? `<option value="${x.id}">#${x.id} — ${escapeHtml(x.fullName)} (${escapeHtml(x.company)})</option>`
                : `<option value="${x.id}">#${x.id} — ${escapeHtml(x.companyName)}</option>`
            ).join("");
            $("#sync-entity-id").html(opts);
        });
    }

    $("#sync-entity-type").on("change", populateSyncEntities);

    function loadConnectorLogs() {
        $.ajax({
            url: "/api/connectors/logs",
            method: "GET",
            data: { type: $("#connector-log-filter").val() },
            success: function (res) {
                state.connectorLogs = res.items || [];
                const rows = state.connectorLogs.map(log => `
                    <tr>
                        <td><span class="badge badge-info">${escapeHtml(log.connectorType)}</span></td>
                        <td>${escapeHtml(log.targetSystem)}</td>
                        <td>${escapeHtml(log.entityType)} #${log.entityId}</td>
                        <td>${log.httpStatusCode || "—"}</td>
                        <td><span class="badge ${log.status === "Success" ? "badge-success" : "badge-danger"}">${escapeHtml(log.status)}</span></td>
                        <td><code>${escapeHtml(log.externalReferenceId || "—")}</code></td>
                        <td>${log.durationMs} ms</td>
                        <td><button class="btn btn-sm btn-secondary btn-inspect-log" data-id="${log.id}">Inspect</button></td>
                    </tr>
                `).join("");
                $("#connector-logs-body").html(rows || `<tr><td colspan="8" class="muted">No connector logs found.</td></tr>`);
            },
            error: (xhr) => showToast(parseAjaxError(xhr), "error")
        });
    }

    $("#connector-log-filter").on("change", loadConnectorLogs);

    $(document).on("click", ".btn-inspect-log", function () {
        const id = $(this).data("id");
        const log = state.connectorLogs.find(l => l.id === id);
        if (!log) return;
        $("#inspector-badge")
            .removeClass("badge-neutral badge-success badge-danger")
            .addClass(log.status === "Success" ? "badge-success" : "badge-danger")
            .text(`${log.connectorType} • ${log.status}`);
        $("#inspector-request").text(log.requestPayload);
        $("#inspector-response").text(log.responsePayload);
    });

    function triggerSync(entityType, entityId, connectorType, targetSystem, customEndpointUrl) {
        const endpoint = entityType === "Lead"
            ? `/api/connectors/sync/lead/${entityId}`
            : `/api/connectors/sync/customer/${entityId}`;

        $.ajax({
            url: endpoint,
            method: "POST",
            contentType: "application/json",
            data: JSON.stringify({
                connectorType,
                targetSystem,
                customEndpointUrl: customEndpointUrl || null
            }),
            success: function (log) {
                const ok = log.status === "Success";
                showToast(ok ? `${connectorType} sync succeeded (${log.externalReferenceId || "OK"})` : "Connector sync failed", ok ? "success" : "error");
                $("#inspector-badge")
                    .removeClass("badge-neutral badge-success badge-danger")
                    .addClass(ok ? "badge-success" : "badge-danger")
                    .text(`${log.connectorType} • ${log.status}`);
                $("#inspector-request").text(log.requestPayload);
                $("#inspector-response").text(log.responsePayload);

                if (state.activeTab === "connectors") loadConnectorLogs();
                if (state.activeTab === "customers") loadCustomers();
                if (state.activeTab === "dashboard") loadDashboard();
            },
            error: (xhr) => showToast(parseAjaxError(xhr), "error")
        });
    }

    $("#connector-sync-form").on("submit", function (e) {
        e.preventDefault();
        triggerSync(
            $("#sync-entity-type").val(),
            $("#sync-entity-id").val(),
            $("#sync-protocol").val(),
            $("#sync-target-system").val(),
            $("#sync-custom-url").val()
        );
    });

    // Initial boot
    loadDashboard();
});

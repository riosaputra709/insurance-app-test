// Insurance Application Dashboard. Reads live data from /api/dashboard/*; nothing is hardcoded.
(() => {
  "use strict";

  const API = "/api/dashboard";
  const $ = (id) => document.getElementById(id);

  const state = { page: 1, pageSize: 10, status: "", sortDesc: true };
  let listRequest = 0; // ignore late responses from older requests

  const money = new Intl.NumberFormat("en-US", { minimumFractionDigits: 2, maximumFractionDigits: 2 });
  const count = new Intl.NumberFormat("en-US");

  // ---- URL <-> state, so a page can be bookmarked or reloaded ----
  function readUrl() {
    const q = new URLSearchParams(location.search);
    const page = parseInt(q.get("page"), 10);
    const size = parseInt(q.get("pageSize"), 10);
    if (page >= 1) state.page = page;
    if ([10, 20, 50, 100].includes(size)) state.pageSize = size;
    if (["Submitted", "Underwriting", "Approved", "Rejected"].includes(q.get("status"))) state.status = q.get("status");
    state.sortDesc = q.get("sort") !== "createdAt asc";
  }

  function writeUrl() {
    const q = new URLSearchParams();
    if (state.page !== 1) q.set("page", state.page);
    if (state.pageSize !== 10) q.set("pageSize", state.pageSize);
    if (state.status) q.set("status", state.status);
    if (!state.sortDesc) q.set("sort", "createdAt asc");
    const qs = q.toString();
    history.replaceState(null, "", qs ? `?${qs}` : location.pathname);
  }

  // ---- API ----
  async function getJson(url) {
    const response = await fetch(url, { headers: { Accept: "application/json" } });
    if (!response.ok) {
      let detail = "";
      try { const p = await response.json(); detail = p.detail || p.title || ""; } catch { /* not JSON */ }
      throw new Error(`The server returned ${response.status}${detail ? `: ${detail}` : ""}.`);
    }
    return response.json();
  }

  // ---- Summary cards ----
  async function loadSummary() {
    const cards = $("cards");
    const error = $("summary-error");
    cards.setAttribute("aria-busy", "true");
    error.hidden = true;
    try {
      const s = await getJson(`${API}/summary`);
      for (const el of cards.querySelectorAll("[data-key]")) {
        el.textContent = count.format(s[el.dataset.key] ?? 0);
      }
    } catch (e) {
      error.textContent = `Could not load the summary. ${e.message}`;
      error.hidden = false;
      for (const el of cards.querySelectorAll("[data-key]")) el.textContent = "–";
    } finally {
      cards.setAttribute("aria-busy", "false");
    }
  }

  // ---- Table ----
  async function loadList() {
    const id = ++listRequest;
    writeUrl();
    setLoading(true);
    $("table-error").hidden = true;

    const q = new URLSearchParams({
      page: state.page,
      pageSize: state.pageSize,
      sort: state.sortDesc ? "createdAt desc" : "createdAt asc",
    });
    if (state.status) q.set("status", state.status);

    try {
      const result = await getJson(`${API}/applications?${q}`);
      if (id !== listRequest) return;

      // Page beyond the end (for example after a filter change): jump to the last page.
      if (result.data.length === 0 && result.totalPages > 0 && state.page > result.totalPages) {
        state.page = result.totalPages;
        return loadList();
      }
      renderRows(result.data);
      renderPager(result);
    } catch (e) {
      if (id !== listRequest) return;
      $("table-error-text").textContent = `Could not load applications. ${e.message}`;
      $("table-error").hidden = false;
      renderRows([]);
      $("empty").hidden = true;
      renderPager({ page: 1, pageSize: state.pageSize, totalCount: 0, totalPages: 0 });
    } finally {
      if (id === listRequest) setLoading(false);
    }
  }

  function setLoading(on) {
    $("loading").hidden = !on;
    $("table-wrap").setAttribute("aria-busy", String(on));
  }

  function cell(text, className) {
    const td = document.createElement("td");
    td.textContent = text; // textContent: no HTML injection from data
    if (className) td.className = className;
    return td;
  }

  function renderRows(items) {
    const tbody = $("rows");
    tbody.replaceChildren();
    for (const a of items) {
      const tr = document.createElement("tr");
      tr.append(
        cell(a.applicationNumber),
        cell(a.customerName),
        cell(a.productCode),
        cell(money.format(a.premium), "num"),
      );
      const statusCell = document.createElement("td");
      const badge = document.createElement("span");
      badge.className = `badge badge-${a.status}`;
      badge.textContent = a.status;
      statusCell.append(badge);
      const created = new Date(a.createdAt);
      const createdCell = cell(created.toLocaleDateString("en-CA")); // YYYY-MM-DD
      createdCell.title = created.toLocaleString();
      tr.append(statusCell, createdCell);
      tbody.append(tr);
    }
    $("empty").hidden = items.length > 0;
  }

  function renderPager({ page, pageSize, totalCount, totalPages }) {
    const from = totalCount === 0 ? 0 : (page - 1) * pageSize + 1;
    const to = Math.min(page * pageSize, totalCount);
    $("range").textContent = `Showing ${count.format(from)}–${count.format(to)} of ${count.format(totalCount)}`;

    const nav = $("pages");
    nav.replaceChildren();
    if (totalPages <= 1) return;

    const button = (label, target, opts = {}) => {
      const b = document.createElement("button");
      b.type = "button";
      b.className = "btn";
      b.textContent = label;
      if (opts.aria) b.setAttribute("aria-label", opts.aria);
      if (target === page && !opts.nav) b.setAttribute("aria-current", "page");
      b.disabled = opts.disabled === true;
      b.addEventListener("click", () => { state.page = target; loadList(); });
      return b;
    };

    nav.append(button("‹", page - 1, { nav: true, aria: "Previous page", disabled: page <= 1 }));
    for (const p of pageNumbers(page, totalPages)) {
      if (p === null) {
        const gap = document.createElement("span");
        gap.className = "gap";
        gap.textContent = "…";
        nav.append(gap);
      } else {
        nav.append(button(String(p), p, { aria: `Page ${p}` }));
      }
    }
    nav.append(button("›", page + 1, { nav: true, aria: "Next page", disabled: page >= totalPages }));
  }

  // 1 … 4 5 [6] 7 8 … 20
  function pageNumbers(current, total) {
    const pages = new Set([1, total, current - 1, current, current + 1]);
    const list = [...pages].filter((p) => p >= 1 && p <= total).sort((a, b) => a - b);
    const out = [];
    list.forEach((p, i) => {
      if (i > 0 && p - list[i - 1] > 1) out.push(null);
      out.push(p);
    });
    return out;
  }

  function renderSort() {
    $("created-header").setAttribute("aria-sort", state.sortDesc ? "descending" : "ascending");
    $("sort-created").querySelector(".sort-icon").textContent = state.sortDesc ? "▼" : "▲";
  }

  // ---- Events ----
  function init() {
    readUrl();
    $("status-filter").value = state.status;
    $("page-size").value = String(state.pageSize);
    renderSort();

    $("status-filter").addEventListener("change", (e) => { state.status = e.target.value; state.page = 1; loadList(); });
    $("page-size").addEventListener("change", (e) => { state.pageSize = Number(e.target.value); state.page = 1; loadList(); });
    $("sort-created").addEventListener("click", () => { state.sortDesc = !state.sortDesc; state.page = 1; renderSort(); loadList(); });
    $("refresh").addEventListener("click", () => { loadSummary(); loadList(); });
    $("retry").addEventListener("click", () => { loadSummary(); loadList(); });

    loadSummary();
    loadList();
  }

  init();
})();

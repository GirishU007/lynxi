// app/src/ui/clinician.js
// Clinician web dashboard screens. Returns HTML strings; events are wired in main.js by data-action.
(function (root) {
  "use strict";
  var D = root.LynxiDomain,
    Api = root.LynxiApi,
    esc = root.LynxiParent.esc,
    REASONS = root.LynxiParent.REASONS;

  var STATUS = { attention: "Needs attention", watch: "Watch", "on-track": "On track", new: "New", consolidation: "Consolidation", completed: "Completed" };
  var VA_VALUES = ["1/10", "2/10", "3/10", "4/10", "5/10", "6/10", "7/10", "8/10", "9/10", "10/10", "Not measurable"];
  var W = D.RULES.adherenceWindowDays;

  function pctBar(pct) {
    if (pct === null) return '<span class="muted">n/a</span>';
    var cls = pct < D.RULES.lowAdherencePct ? "low" : pct < D.RULES.onTrackPct ? "mid" : "high";
    return '<div class="pct"><div class="track"><div class="' + cls + '" style="width:' + pct + '%"></div></div><b>' + pct + "%</b></div>";
  }

  function regimeLabel(p) {
    var ph = D.phase(p);
    if (ph === "completed") return "Finished";
    if (ph === "consolidation") return D.FILTERS[p.consolidation.filter];
    return D.REGIMES[p.prescription.regime].short;
  }

  function nextControlText(p, t) {
    if (D.phase(p) === "completed") return "–";
    var nc = D.nextControl(p, t);
    if (!nc) return D.phase(p) === "consolidation" ? "Final control" : "All done";
    return nc.label + " · " + D.formatDate(nc.dueDate);
  }

  function rows(st) {
    var t = Api.today(),
      q = st.filters.q.trim().toLowerCase();
    var order = { attention: 0, watch: 1, new: 2, "on-track": 3, consolidation: 4, completed: 5 };
    var list = Api.patients()
      .map(function (p) {
        return { p: p, status: D.status(p, t), flags: D.flags(p, t), aw: D.adherencePct(p, t), a28: D.windowAdherencePct(p, t, 28) };
      })
      .filter(function (r) {
        if (st.filters.status !== "all" && r.status !== st.filters.status) return false;
        if (st.filters.clinician !== "all" && r.p.clinicianId !== st.filters.clinician) return false;
        return !q || (r.p.firstName + " " + r.p.lastName).toLowerCase().indexOf(q) >= 0;
      })
      .sort(function (a, b) {
        return order[a.status] - order[b.status] || (a.aw === null ? 101 : a.aw) - (b.aw === null ? 101 : b.aw);
      });
    if (!list.length) return '<tr><td colspan="7" class="empty">No children match these filters.</td></tr>';
    return list
      .map(function (r) {
        var p = r.p,
          last = D.lastLogDate(p),
          patching = D.phase(p) === "patching";
        var lastTxt = !patching ? "–" : !last ? "Never" : last === t ? "Today" : D.daysBetween(last, t) === 1 ? "Yesterday" : D.daysBetween(last, t) + " days ago";
        var fl = r.flags
          .map(function (f) {
            return '<span class="flag ' + f.severity + '">' + esc(f.label) + "</span>";
          })
          .join("");
        return (
          '<tr data-action="open-patient" data-id="' + p.id + '" tabindex="0"><td><strong>' + esc(p.firstName + " " + p.lastName) + "</strong><span>" + D.ageYears(p.dob, t) + " years · " + esc(p.cause) + '</span></td><td><span class="badge ' + r.status + '">' + STATUS[r.status] + '</span><div class="flags">' + fl + '</div></td><td class="nw">' + regimeLabel(p) + "</td><td>" + (patching ? pctBar(r.aw) : '<span class="muted">–</span>') + "</td><td>" + pctBar(r.a28) + '</td><td class="nw">' + lastTxt + '</td><td class="nw">' + nextControlText(p, t) + "</td></tr>"
        );
      })
      .join("");
  }

  function list(st) {
    var t = Api.today(),
      counts = { all: 0, attention: 0, watch: 0, "on-track": 0, new: 0, consolidation: 0, completed: 0 };
    Api.patients().forEach(function (p) {
      counts.all++;
      counts[D.status(p, t)]++;
    });
    var h = '<div class="w-top"><div><h1>Children in treatment</h1><p class="muted">' + esc(Api.practice().name) + " · " + D.formatDate(t) + '</p></div><div class="bell" title="Simulated: in the real product these go to your phone"><span>🔔</span><div><strong>' + counts.attention + " alert" + (counts.attention === 1 ? "" : "s") + " sent to your phone</strong><em>One per child needing attention</em></div></div></div>";
    h += '<div class="kpis"><div class="kpi red"><strong>' + counts.attention + '</strong><span>need attention</span></div><div class="kpi amber"><strong>' + counts.watch + '</strong><span>to watch</span></div><div class="kpi green"><strong>' + counts["on-track"] + '</strong><span>on track</span></div><div class="kpi purple"><strong>' + counts.consolidation + "</strong><span>in consolidation</span></div></div>";
    h += '<div class="toolbar"><div class="seg">';
    [["all", "All"], ["attention", "Needs attention"], ["watch", "Watch"], ["on-track", "On track"], ["new", "New"], ["consolidation", "Consolidation"]].forEach(function (s) {
      h += '<button class="' + (st.filters.status === s[0] ? "on" : "") + '" data-action="filter-status" data-value="' + s[0] + '">' + s[1] + " <i>" + counts[s[0]] + "</i></button>";
    });
    h += '</div><select data-change="filter-clinician"><option value="all">All clinicians</option>';
    Api.clinicians().forEach(function (c) {
      h += '<option value="' + c.id + '"' + (st.filters.clinician === c.id ? " selected" : "") + ">" + esc(c.name) + "</option>";
    });
    h += '</select><input type="search" id="pt-search" placeholder="Search by name" value="' + esc(st.filters.q) + '"></div>';
    h += '<div class="tablewrap"><table><thead><tr><th>Child</th><th>Status and flags</th><th>Regime</th><th>Last ' + W + " days</th><th>Last 28 days</th><th>Last session</th><th>Next control</th></tr></thead><tbody id=\"pt-rows\">" + rows(st) + "</tbody></table></div>";
    return h;
  }

  function chart(p, t) {
    var Wd = 700,
      H = 190,
      pad = 28,
      n = 28,
      bw = (Wd - pad * 2) / n,
      max = 0,
      i,
      k;
    for (i = n - 1; i >= 0; i--) {
      k = D.addDays(t, -i);
      max = Math.max(max, D.loggedMinutes(p, k), D.prescribedMinutes(p, k));
    }
    max = Math.max(max, 60) * 1.1;
    var y = function (m) {
      return H - pad - (m / max) * (H - pad * 1.5);
    };
    var s = '<svg viewBox="0 0 ' + Wd + " " + H + '" class="chart" role="img" aria-label="Hours patched per day, last 28 days">';
    s += '<line x1="' + pad + '" x2="' + (Wd - pad) + '" y1="' + y(0) + '" y2="' + y(0) + '" stroke="#c5ced6"/>';
    var prev = null,
      path = "";
    for (i = n - 1; i >= 0; i--) {
      k = D.addDays(t, -i);
      var x = pad + (n - 1 - i) * bw,
        lg = D.loggedMinutes(p, k),
        rx = D.prescribedMinutes(p, k);
      var col = !rx ? "#c5ced6" : lg >= rx + D.RULES.overTimeMinutes ? "#f6ae2d" : lg >= rx ? "#2a9d8f" : lg >= rx / 2 ? "#4fb9c4" : "#f2545b";
      if (lg) s += '<rect x="' + (x + 3) + '" y="' + y(lg) + '" width="' + (bw - 6) + '" height="' + (y(0) - y(lg)) + '" rx="3" fill="' + col + '"><title>' + D.formatDate(k) + ": " + D.formatMinutes(lg) + (rx ? " of " + D.formatMinutes(rx) : "") + "</title></rect>";
      else if (rx) s += '<rect x="' + (x + 3) + '" y="' + (y(0) - 3) + '" width="' + (bw - 6) + '" height="3" fill="#f2545b"><title>' + D.formatDate(k) + ": nothing recorded</title></rect>";
      if (rx) {
        if (prev !== rx) path += "M" + x + " " + y(rx);
        path += "H" + (x + bw);
        prev = rx;
      } else prev = null;
      if (i % 7 === 0) s += '<text x="' + (x + bw / 2) + '" y="' + (H - 8) + '" text-anchor="middle">' + D.formatDate(k).replace(/ \d{4}$/, "") + "</text>";
    }
    s += '<path d="' + path + '" stroke="#14213d" stroke-width="1.5" stroke-dasharray="5 4" fill="none"/></svg>';
    return s + '<div class="legend"><span style="background:#2a9d8f"></span>Time done<span style="background:#4fb9c4"></span>Half or more<span style="background:#f2545b"></span>Under half or none<span style="background:#f6ae2d"></span>1 h or more past the alarm<span class="dash"></span>Prescribed</div>';
  }

  function lastAcuity(p, date) {
    for (var i = p.acuity.length - 1; i >= 0; i--) if (p.acuity[i].date === date && p.acuity[i].eye === p.amblyopicEye) return p.acuity[i].value;
    return null;
  }

  function pathway(p, t) {
    var ph = D.phase(p),
      h = '<div class="path">';
    function step(cls, title, sub) {
      h += '<div class="step ' + cls + '"><i></i><strong>' + title + "</strong><span>" + sub + "</span></div>";
    }
    step("done", "First visit", D.formatDate(p.firstVisitDate) + " · VA " + esc(lastAcuity(p, p.firstVisitDate) || "n/a"));
    D.controls(p, t).forEach(function (c) {
      step(c.state, c.label, c.visit ? D.formatDate(c.visit.date) + " · VA " + esc(lastAcuity(p, c.visit.date) || "n/a") : (c.state === "overdue" ? "Overdue, was " : "Due ") + D.formatDate(c.dueDate));
    });
    step(ph === "patching" ? "upcoming" : ph === "consolidation" ? "due" : "done", "Consolidation", p.consolidation ? D.FILTERS[p.consolidation.filter] + " since " + D.formatDate(p.consolidation.startDate) : "Ryser or Press-On filter");
    var fin = null;
    p.visits.forEach(function (v) {
      if (v.control === "final") fin = v;
    });
    step(fin ? "done" : "upcoming", "Final control", fin ? D.formatDate(fin.date) + " · VA " + esc(lastAcuity(p, fin.date) || "n/a") : "Visual acuity, then close");
    return h + "</div>";
  }

  function detail(st) {
    var p = Api.patient(st.route.id),
      t = Api.today(),
      c = Api.clinician(p.clinicianId),
      fl = D.flags(p, t),
      stt = D.status(p, t),
      ph = D.phase(p),
      tier = D.gameTier(p);
    var patched = p.amblyopicEye === "left" ? "right" : "left";
    var a5 = D.adherencePct(p, t),
      a28 = D.windowAdherencePct(p, t, 28);
    var h = '<div class="w-top"><div><button class="link" data-action="back">← All children</button><h1>' + esc(p.firstName + " " + p.lastName) + ' <span class="badge ' + stt + '">' + STATUS[stt] + '</span></h1><p class="muted">' + D.ageYears(p.dob, t) + " years · " + esc(p.cause) + " amblyopia, " + p.amblyopicEye + " eye · " + (p.glasses ? "wears glasses" : "no glasses") + " · " + esc(p.guardian.relation) + ": " + esc(p.guardian.name) + " · followed by " + esc(c.name) + '</p></div><div class="actions">';
    if (ph === "patching") h += '<button class="btn ghost" data-action="open-modal" data-modal="control">Record control</button><button class="btn ghost" data-action="open-modal" data-modal="consol">Start consolidation</button><button class="btn primary" data-action="open-modal" data-modal="rx">Change regime</button>';
    if (ph === "consolidation") h += '<button class="btn ghost" data-action="open-modal" data-modal="control">Record control</button><button class="btn primary" data-action="complete">Complete treatment</button>';
    h += "</div></div>";
    if (st.pageError) h += '<div class="alerts"><div class="alert high">' + esc(st.pageError) + "</div></div>";
    if (fl.length)
      h += '<div class="alerts">' + fl.map(function (f) { return '<div class="alert ' + f.severity + '">' + esc(f.label) + "</div>"; }).join("") + "</div>";
    h += '<div class="kpis"><div class="kpi"><strong>' + (ph === "patching" && a5 !== null ? a5 + "%" : "–") + "</strong><span>last " + W + ' days</span></div><div class="kpi"><strong>' + (a28 === null ? "–" : a28 + "%") + '</strong><span>last 28 days</span></div><div class="kpi"><strong>' + (ph === "patching" ? D.streak(p, t) : "–") + '</strong><span>day streak</span></div><div class="kpi"><strong>' + (ph === "patching" ? D.formatMinutes(D.loggedMinutes(p, t)) : "–") + '</strong><span>recorded today</span></div><div class="kpi"><strong class="sm">' + { patching: "Patching", consolidation: "Consolidation", completed: "Completed" }[ph] + "</strong><span>phase</span></div></div>";
    h += '<div class="grid"><section class="panel wide"><h2>Treatment pathway</h2>' + pathway(p, t) + "</section>";
    h += '<section class="panel wide"><h2>Hours patched per day, last 28 days</h2>' + chart(p, t) + "</section>";
    h += '<section class="panel"><h2>Prescription</h2><dl>';
    if (ph === "patching") h += "<dt>Regime</dt><dd>" + D.REGIMES[p.prescription.regime].label + " (" + D.formatMinutes(D.REGIMES[p.prescription.regime].minutes) + ")</dd><dt>Eye covered</dt><dd>" + patched + " eye</dd><dt>Patch</dt><dd>" + esc(p.prescription.patchType) + "</dd><dt>Since</dt><dd>" + D.formatDate(p.prescription.startDate) + "</dd>";
    else h += "<dt>Patching</dt><dd>Stopped " + D.formatDate(p.consolidation.startDate) + "</dd><dt>Filter</dt><dd>" + D.FILTERS[p.consolidation.filter] + "</dd><dt>Started by</dt><dd>" + esc(p.consolidation.by) + "</dd>";
    h += "<dt>Family notified</dt><dd>" + (p.pendingUpdate ? (p.pendingUpdate.acknowledged ? "Seen by the family" : "Sent " + D.formatDate(p.pendingUpdate.sentDate) + ", not yet seen") : "No change pending") + "</dd></dl>";
    var hist = p.prescriptionHistory.slice();
    if (ph !== "patching") hist.push({ regime: p.prescription.regime, startDate: p.prescription.startDate, endDate: p.consolidation.startDate });
    if (hist.length) h += '<p class="muted small">Earlier: ' + hist.map(function (x) { return D.REGIMES[x.regime].short + " (" + D.formatDate(x.startDate) + " to " + D.formatDate(x.endDate) + ")"; }).join("; ") + "</p>";
    h += '<p class="muted small"><span class="soonlink">Open patient file (AREA / Doctolib) · planned</span></p></section>';
    h += '<section class="panel"><h2>First visit</h2><dl><dt>Date</dt><dd>' + D.formatDate(p.firstVisitDate) + "</dd><dt>Lang test</dt><dd>" + (p.baseline.lang === null ? "Not done" : p.baseline.lang + "/3") + "</dd><dt>TNO test</dt><dd>" + esc(p.baseline.tno) + "</dd><dt>Game tier</dt><dd>" + (tier ? "Tier " + tier.code + " (" + tier.label + ")" : "Not set: acuity not in tenths") + ' <span class="muted">· planned</span></dd></dl></section>';
    h += '<section class="panel"><h2>Visual acuity</h2><table class="mini"><thead><tr><th>Date</th><th>Eye</th><th>Acuity</th><th>Test</th></tr></thead><tbody>';
    p.acuity
      .slice()
      .reverse()
      .forEach(function (a) {
        h += "<tr><td>" + D.formatDate(a.date) + "</td><td>" + a.eye + (a.eye === p.amblyopicEye ? " (amblyopic)" : "") + "</td><td><strong>" + esc(a.value) + "</strong></td><td>" + esc(a.test) + "</td></tr>";
      });
    h += "</tbody></table></section>";
    h += '<section class="panel"><h2>Reported by the family</h2>';
    if (!p.dayReports.length) h += '<p class="muted">No hard days reported.</p>';
    p.dayReports
      .slice()
      .reverse()
      .forEach(function (r) {
        h += '<div class="li"><div><strong>' + REASONS[r.reason] + "</strong><span>" + D.formatDate(r.date) + (r.note ? " · " + esc(r.note) : "") + (r.reason === "skin" ? " · skin tips shown to the family" : r.reason === "refused" ? " · brave bonus offered" : "") + "</span></div></div>";
      });
    h += "</section>";
    h += '<section class="panel wide"><h2>Notes</h2><div class="noteadd"><input id="f-newnote" type="text" maxlength="200" placeholder="Add a note for the file"><button class="btn ghost" data-action="add-note">Add</button></div>';
    if (!p.notes.length) h += '<p class="muted">No notes yet.</p>';
    p.notes.forEach(function (n) {
      h += '<div class="li"><div><strong>' + esc(n.author) + " · " + D.formatDate(n.date) + "</strong><span>" + esc(n.text) + "</span></div></div>";
    });
    return h + "</section></div>";
  }

  function modal(st) {
    if (["rx", "control", "consol"].indexOf(st.modal) < 0) return "";
    var p = Api.patient(st.route.id),
      t = Api.today(),
      body;
    if (st.modal === "rx") {
      body = "<h3>Change regime for " + esc(p.firstName) + '</h3><p class="muted small">Takes effect today. The family is notified in the app and asked to confirm.</p><label>Regime<select id="f-regime">';
      Object.keys(D.REGIMES).forEach(function (k) {
        body += '<option value="' + k + '"' + (k === p.prescription.regime ? " selected" : "") + ">" + D.REGIMES[k].label + (k === p.prescription.regime ? " (current)" : "") + "</option>";
      });
      body += '</select></label><label>Message to the family<textarea id="f-msg" rows="3" maxlength="240" placeholder="Why the change, in plain words"></textarea></label><p class="err" id="f-err"></p><div class="row"><button class="btn ghost" data-action="close-modal">Cancel</button><button class="btn primary" data-action="save-rx">Save and notify family</button></div>';
    } else if (st.modal === "control") {
      var nc = D.nextControl(p, t),
        opts = "";
      D.controls(p, t).forEach(function (k) {
        if (!k.visit) opts += '<option value="' + k.code + '"' + (nc && nc.code === k.code ? " selected" : "") + ">" + k.label + " control (due " + D.formatDate(k.dueDate) + ")</option>";
      });
      if (D.phase(p) === "consolidation") opts += '<option value="final"' + (nc ? "" : " selected") + ">Final control</option>";
      body = "<h3>Record a control for " + esc(p.firstName) + '</h3><p class="muted small">Every control records visual acuity for the amblyopic (' + p.amblyopicEye + ') eye.</p><label>Control<select id="f-control">' + opts + '</select></label><label>Visual acuity<select id="f-va"><option value="">Choose</option>';
      VA_VALUES.forEach(function (v) {
        body += "<option>" + v + "</option>";
      });
      body += '</select></label><label>Test<select id="f-test"><option>Symbols</option><option>Letters</option><option>Preferential looking</option></select></label><p class="err" id="f-err">' + (opts ? "" : "All controls are already recorded.") + '</p><div class="row"><button class="btn ghost" data-action="close-modal">Cancel</button><button class="btn primary" data-action="save-control">Save control</button></div>';
    } else {
      body = "<h3>Start consolidation for " + esc(p.firstName) + '</h3><p class="muted small">Patching stops today. The family is told the filter takes over.</p><label>Filter<select id="f-filter">';
      Object.keys(D.FILTERS).forEach(function (k) {
        body += '<option value="' + k + '">' + D.FILTERS[k] + "</option>";
      });
      body += '</select></label><p class="err" id="f-err"></p><div class="row"><button class="btn ghost" data-action="close-modal">Cancel</button><button class="btn primary" data-action="save-consol">Start consolidation</button></div>';
    }
    return '<div class="w-modal"><div class="dialog">' + body + "</div></div>";
  }

  function render(st) {
    var me = Api.currentClinician();
    return (
      '<div class="web"><aside><div class="brand">' + root.LynxiParent.mascot(30) + '<b>Lynxi</b><em>for clinicians</em></div><nav><a class="on">Children</a><a class="off" title="Planned">Practice settings</a><a class="off" title="Planned">Export</a></nav><div class="me"><strong>' + esc(me.name) + "</strong><span>" + me.role + '</span></div></aside><main id="w-main">' + (st.route.page === "detail" ? detail(st) : list(st)) + "</main>" + modal(st) + "</div>"
    );
  }

  root.LynxiClinician = { render: render, rows: rows };
})(window);

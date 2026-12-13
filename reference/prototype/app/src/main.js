// app/src/main.js
// App shell: view switcher (web / mobile / side by side), SME review notes, event wiring and the patch timer with its end-of-time alarm.
(function (root) {
  "use strict";
  var D = root.LynxiDomain,
    Api = root.LynxiApi,
    Parent = root.LynxiParent,
    Clin = root.LynxiClinician,
    Notes = root.LynxiNotes;

  var st = {
    view: root.innerWidth < 900 ? "parent" : "side",
    notesOpen: false,
    parentTab: "today",
    timer: { running: false, startedAt: 0, bonusSec: 0, activity: "Drawing", alarmed: false },
    modal: null,
    route: { page: "list", id: null },
    filters: { status: "all", clinician: "all", q: "" },
    pageError: null,
  };
  var toastTimer = null,
    audio = null;

  function $(id) {
    return document.getElementById(id);
  }

  function toast(msg) {
    var t = $("toast");
    t.textContent = msg;
    t.className = "show";
    clearTimeout(toastTimer);
    toastTimer = setTimeout(function () {
      t.className = "";
    }, 2600);
  }

  function elapsedSec() {
    return Math.floor((Date.now() - st.timer.startedAt) / 1000) + st.timer.bonusSec;
  }

  /** SME (Q15): three short beeps when the prescribed time is reached. Silent if the browser refuses audio. */
  function beep() {
    try {
      audio = audio || new (root.AudioContext || root.webkitAudioContext)();
      [0, 0.35, 0.7].forEach(function (at) {
        var o = audio.createOscillator(),
          g = audio.createGain();
        o.frequency.value = 880;
        g.gain.value = 0.15;
        o.connect(g);
        g.connect(audio.destination);
        o.start(audio.currentTime + at);
        o.stop(audio.currentTime + at + 0.2);
      });
    } catch (e) {
      /* no sound available: the flashing alarm still shows */
    }
  }

  /** Updates the running timer and raises the alarm when today's saved time plus the running session reaches the prescribed time. */
  function paintTimer() {
    if (!st.timer.running) return;
    var s = elapsedSec(),
      p = Api.parentPatient(),
      t = Api.today();
    var due = D.loggedMinutes(p, t) * 60 + s >= D.prescribedMinutes(p, t) * 60;
    if (due && !st.timer.alarmed) {
      st.timer.alarmed = true;
      beep();
    }
    var el = $("timer-readout");
    if (!el) return;
    var h = Math.floor(s / 3600),
      m = Math.floor((s % 3600) / 60),
      sec = s % 60;
    el.textContent = (h ? h + ":" : "") + (m < 10 ? "0" : "") + m + ":" + (sec < 10 ? "0" : "") + sec;
    if ($("alarm")) $("alarm").hidden = !due;
    if ($("phone")) $("phone").classList.toggle("alarming", due);
  }

  function notesBar() {
    var keys = [];
    if (st.view !== "parent") keys.push(st.route.page === "detail" ? "clin-detail" : "clin-list");
    if (st.view !== "clinician") keys.push("parent-" + st.parentTab);
    var n = { resolved: 0, fresh: 0, open: 0 };
    keys.forEach(function (k) {
      n.resolved += Notes[k].resolved.length;
      n.fresh += Notes[k].fresh.length;
      n.open += Notes[k].open.length;
    });
    var h = '<button class="review-toggle" data-action="toggle-notes"><b>SME Review Notes</b><span><em class="r">' + n.resolved + ' resolved by Chrysanthi</em><em class="f">' + n.fresh + ' new questions</em><em class="o">' + n.open + " still open</em></span><i>" + (st.notesOpen ? "Hide ▲" : "Show ▼") + "</i></button>";
    if (st.notesOpen) {
      h += '<div class="review-body">';
      keys.forEach(function (k) {
        var s = Notes[k];
        function block(cls, title, items) {
          return items.length ? '<h5 class="' + cls + '">' + title + "</h5><ul>" + items.map(function (x) { return "<li>" + Parent.esc(x) + "</li>"; }).join("") + "</ul>" : "";
        }
        h += "<div><h4>" + s.title + "</h4>" + block("f", "New, for the next walkthrough", s.fresh) + block("r", "Resolved by Chrysanthi (now built in)", s.resolved) + block("o", "Still open from last time", s.open) + "</div>";
      });
      h += '<p class="muted small">Numbers match docs/01-functional-specifications.md, section 6. Demo data only: every child, parent and clinician shown is fictional.</p></div>';
    }
    return h;
  }

  function render() {
    var ms = $("m-screen"),
      wm = $("w-main"),
      mScroll = ms ? ms.scrollTop : 0,
      wScroll = wm ? wm.scrollTop : 0;
    $("review").innerHTML = notesBar();
    var stage = $("stage");
    stage.className = "view-" + st.view;
    stage.innerHTML =
      (st.view !== "parent" ? Clin.render(st) : "") +
      (st.view !== "clinician" ? '<div class="phonewrap"><p class="phonecap">Parent app · demo family of ' + Parent.esc(Api.parentPatient().firstName + " " + Api.parentPatient().lastName) + "</p>" + Parent.render(st) + "</div>" : "");
    var sw = "";
    [["clinician", "Web · clinician"], ["parent", "Mobile · parent"], ["side", "Side by side"]].forEach(function (v) {
      sw += '<button class="' + (st.view === v[0] ? "on" : "") + '" data-action="view" data-value="' + v[0] + '">' + v[1] + "</button>";
    });
    $("switcher").innerHTML = sw + '<button class="reset" data-action="reset" title="Reload the demo data">Reset demo</button>';
    if ($("m-screen")) $("m-screen").scrollTop = mScroll;
    if ($("w-main")) $("w-main").scrollTop = wScroll;
    paintTimer();
  }

  function val(id) {
    var el = $(id);
    return el ? el.value : "";
  }

  /** Runs an API call from a modal; shows the error in the modal and keeps it open if the rule is broken. */
  function guarded(fn, okMsg) {
    try {
      fn();
      st.modal = null;
      toast(okMsg);
    } catch (e) {
      if ($("f-err")) $("f-err").textContent = e.message;
      return false;
    }
  }

  /** Closes a clinician dialog without touching a sheet open on the parent's phone. */
  function clearWebModal() {
    if (["rx", "control", "consol"].indexOf(st.modal) >= 0) st.modal = null;
  }

  var actions = {
    view: function (el) {
      st.view = el.dataset.value;
    },
    "toggle-notes": function () {
      st.notesOpen = !st.notesOpen;
    },
    reset: function () {
      st.timer.running = false;
      st.modal = null;
      st.pageError = null;
      st.route = { page: "list", id: null };
      Api.reset();
      toast("Demo data reloaded");
    },
    tab: function (el) {
      st.parentTab = el.dataset.tab;
      st.modal = null;
    },
    "pick-activity": function (el) {
      st.timer.activity = el.dataset.value;
    },
    "timer-start": function () {
      st.timer = { running: true, startedAt: Date.now(), bonusSec: 0, activity: st.timer.activity, alarmed: false };
      try {
        audio = audio || new (root.AudioContext || root.webkitAudioContext)(); // created on a tap so the alarm is allowed to sound later
      } catch (e) {
        audio = null;
      }
    },
    "timer-skip": function () {
      st.timer.bonusSec += 60 * 60;
    },
    "timer-stop": function () {
      var minutes = Math.min(D.RULES.maxSessionMinutes, Math.max(1, Math.round(elapsedSec() / 60)));
      st.timer.running = false;
      Api.logTimerSession(Api.parentPatient().id, minutes, st.timer.activity);
      toast("Saved " + D.formatMinutes(minutes) + " of patching");
    },
    "open-modal": function (el) {
      st.modal = el.dataset.modal;
      st.pageError = null;
    },
    "close-modal": function () {
      st.modal = null;
    },
    "save-hardday": function () {
      var r = document.querySelector('input[name="f-reason"]:checked').value;
      Api.reportDay(Api.parentPatient().id, r, val("f-note").trim());
      st.modal = r === "skin" ? "skin-advice" : r === "refused" ? "refuse-bonus" : null;
      toast("Sent to your clinician");
    },
    "save-treat": function () {
      var v = val("f-treat").trim();
      if (v) Api.setTreat(Api.parentPatient().id, v);
      st.modal = null;
    },
    "del-session": function (el) {
      Api.deleteSession(Api.parentPatient().id, el.dataset.id);
      toast("Session removed");
    },
    "open-gift": function () {
      var won = Api.openGift(Api.parentPatient().id);
      if (won) toast("New sticker " + won.join(" "));
    },
    "toggle-reminder": function () {
      var p = Api.parentPatient();
      Api.setReminder(p.id, !p.reminders.enabled, p.reminders.time);
    },
    "ack-update": function () {
      Api.acknowledgeUpdate(Api.parentPatient().id);
      toast("Thank you. Your clinician can see you have read it.");
    },
    "filter-status": function (el) {
      st.filters.status = el.dataset.value;
    },
    "open-patient": function (el) {
      st.route = { page: "detail", id: el.dataset.id };
      clearWebModal();
      st.pageError = null;
      setTimeout(function () {
        if ($("w-main")) $("w-main").scrollTop = 0;
      }, 0);
    },
    back: function () {
      st.route = { page: "list", id: null };
      clearWebModal();
      st.pageError = null;
    },
    "save-rx": function () {
      return guarded(function () {
        Api.changeRegime(st.route.id, val("f-regime"), val("f-msg").trim());
      }, "Regime changed. The family has been notified.");
    },
    "save-control": function () {
      return guarded(function () {
        Api.recordControl(st.route.id, val("f-control"), val("f-va"), val("f-test"));
      }, "Control recorded");
    },
    "save-consol": function () {
      return guarded(function () {
        Api.startConsolidation(st.route.id, val("f-filter"));
      }, "Consolidation started. The family has been notified.");
    },
    complete: function () {
      try {
        Api.completeTreatment(st.route.id);
        st.pageError = null;
        toast("Treatment completed");
      } catch (e) {
        st.pageError = e.message;
      }
    },
    "add-note": function () {
      var v = val("f-newnote").trim();
      if (!v) return false;
      Api.addNote(st.route.id, v);
    },
  };

  document.addEventListener("click", function (e) {
    var el = e.target.closest("[data-action]");
    if (!el) return;
    var fn = actions[el.dataset.action];
    if (fn && fn(el) !== false) render();
  });
  document.addEventListener("keydown", function (e) {
    if (e.key === "Enter" && e.target.matches && e.target.matches("tr[data-action]")) e.target.click();
    if (e.key === "Escape" && st.modal) {
      st.modal = null;
      render();
    }
  });
  document.addEventListener("input", function (e) {
    if (e.target.id === "pt-search") {
      st.filters.q = e.target.value;
      $("pt-rows").innerHTML = Clin.rows(st); // update rows only, so the search box keeps focus
    }
  });
  document.addEventListener("change", function (e) {
    if (e.target.dataset && e.target.dataset.change === "filter-clinician") {
      st.filters.clinician = e.target.value;
      render();
    }
  });

  Api.reset();
  render();
  setInterval(paintTimer, 1000);
  root.LynxiState = st; // exposed for debugging in the browser console
})(window);

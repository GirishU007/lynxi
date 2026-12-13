// app/src/ui/parent.js
// Parent / child mobile app screens. Returns HTML strings; all events are wired in main.js by data-action.
(function (root) {
  "use strict";
  var D = root.LynxiDomain,
    Api = root.LynxiApi;

  var REASONS = { refused: "Refused the patch", skin: "Skin irritation", ill: "Unwell today", forgot: "We forgot", other: "Something else" };
  // SME (Q4): Chrysanthi's own advice for skin irritation, in her order.
  var SKIN_TIPS = ["Try a different size of patch.", "Put a repair cream on the skin at night (for example Cicalfate).", "Switch to a silicone patch."];

  function esc(s) {
    return String(s).replace(/[&<>"']/g, function (c) {
      return { "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c];
    });
  }

  /** Lynxi mascot: an original lynx cub wearing an eye patch. */
  function mascot(size) {
    return (
      '<svg class="mascot" width="' + size + '" height="' + size + '" viewBox="0 0 64 64" aria-hidden="true">' +
      '<path d="M10 6l10 14M54 6L44 20" stroke="#3b2a1a" stroke-width="3" stroke-linecap="round"/>' +
      '<path d="M12 10l12 12H10zM52 10L40 22h14z" fill="#e8a24a"/>' +
      '<ellipse cx="32" cy="36" rx="22" ry="20" fill="#f3b765"/>' +
      '<path d="M10 40l-6 6 9-1zM54 40l6 6-9-1z" fill="#fbe3bd"/>' +
      '<ellipse cx="32" cy="44" rx="11" ry="8" fill="#fff4e0"/>' +
      '<rect x="15" y="27" width="15" height="11" rx="4" fill="#0092a3"/><path d="M12 25l40 6" stroke="#0092a3" stroke-width="2"/>' +
      '<circle cx="42" cy="33" r="3.4" fill="#3b2a1a"/><circle cx="43" cy="32" r="1" fill="#fff"/>' +
      '<path d="M30 42h4l-2 3z" fill="#3b2a1a"/><path d="M32 45c-2 3-5 3-6 1M32 45c2 3 5 3 6 1" stroke="#3b2a1a" stroke-width="1.4" fill="none" stroke-linecap="round"/>' +
      "</svg>"
    );
  }

  function ring(pct, label, sub) {
    var r = 62,
      c = 2 * Math.PI * r,
      off = c * (1 - Math.min(pct, 100) / 100);
    return (
      '<div class="ring"><svg viewBox="0 0 160 160" width="176" height="176">' +
      '<circle cx="80" cy="80" r="' + r + '" fill="none" stroke="#e3eef0" stroke-width="14"/>' +
      '<circle cx="80" cy="80" r="' + r + '" fill="none" stroke="' + (pct >= 100 ? "#2a9d8f" : "#0092a3") + '" stroke-width="14" stroke-linecap="round" stroke-dasharray="' + c + '" stroke-dashoffset="' + off + '" transform="rotate(-90 80 80)"/>' +
      '</svg><div class="ring-text"><strong>' + label + "</strong><span>" + sub + "</span></div></div>"
    );
  }

  /**
   * SME (Q2): an "imaginary child" showing which eye is the right eye (RE) and which the left (LE).
   * Drawn facing us, so the child's right eye is on the left of the picture.
   */
  function avatar(patchedEye) {
    function eye(cx, side) {
      if (patchedEye === side) return '<ellipse cx="' + cx + '" cy="74" rx="19" ry="15" fill="#0092a3" stroke="#00788a" stroke-width="2.5"/><path d="M' + (cx - 5) + " 74l4 4 7-8" + '" stroke="#fff" stroke-width="3" fill="none" stroke-linecap="round" stroke-linejoin="round"/>';
      return '<ellipse cx="' + cx + '" cy="74" rx="11" ry="9" fill="#fff"/><circle cx="' + cx + '" cy="74" r="5.5" fill="#3b2a1a"/><circle cx="' + (cx + 2) + '" cy="72" r="1.6" fill="#fff"/>';
    }
    function tag(x, side) {
      var on = patchedEye === side;
      return '<g><rect x="' + (x - 34) + '" y="128" width="68" height="24" rx="12" fill="' + (on ? "#0092a3" : "#e3eef0") + '"/><text x="' + x + '" y="144.5" text-anchor="middle" font-size="12" font-weight="700" fill="' + (on ? "#fff" : "#5f6b7a") + '">' + (side === "right" ? "RE" : "LE") + (on ? " · patch" : "") + "</text></g>";
    }
    return (
      '<svg class="avatar" viewBox="0 0 200 158" role="img" aria-label="Drawing of a child with a patch on the ' + patchedEye + ' eye">' +
      '<path d="M44 70c0-40 28-58 56-58s56 18 56 58c-8-14-20-22-30-24-14 6-52 8-66 0-8 4-14 12-16 24z" fill="#6b4226"/>' +
      '<ellipse cx="100" cy="76" rx="50" ry="48" fill="#f6cfa8"/>' +
      '<path d="M50 62c8-22 30-30 50-30s42 8 50 30c-10-10-22-14-30-14-14 5-40 5-56 0-6 2-10 6-14 14z" fill="#6b4226"/>' +
      '<ellipse cx="50" cy="80" rx="6" ry="9" fill="#f6cfa8"/><ellipse cx="150" cy="80" rx="6" ry="9" fill="#f6cfa8"/>' +
      eye(80, "right") + eye(120, "left") +
      '<path d="M88 100c7 7 17 7 24 0" stroke="#b5533c" stroke-width="3" fill="none" stroke-linecap="round"/>' +
      '<circle cx="72" cy="94" r="5" fill="#f4a9a0" opacity=".6"/><circle cx="128" cy="94" r="5" fill="#f4a9a0" opacity=".6"/>' +
      tag(62, "right") + tag(138, "left") +
      "</svg>"
    );
  }

  function regimeOf(p) {
    return D.REGIMES[p.prescription.regime];
  }

  function head(p, sub) {
    return '<div class="m-head">' + mascot(44) + "<div><h2>" + esc(p.firstName) + "'s patching</h2><span>" + sub + "</span></div></div>";
  }

  function today(st) {
    var p = Api.parentPatient(),
      t = Api.today(),
      ph = D.phase(p);
    var pu = p.pendingUpdate && !p.pendingUpdate.acknowledged ? p.pendingUpdate : null;
    var h = head(p, D.formatDate(t));
    if (pu) h += '<button class="banner" data-action="tab" data-tab="care"><strong>New instruction from ' + esc(pu.by) + "</strong><span>" + (pu.regime ? "Now: " + D.REGIMES[pu.regime].label.toLowerCase() + "." : "The patching phase is over.") + " Tap to read and confirm.</span></button>";
    if (ph !== "patching") {
      h += '<div class="card center"><div class="giftbox">' + (ph === "completed" ? "🏆" : "👓") + "</div><h3>" + (ph === "completed" ? "Treatment finished" : "Consolidation phase") + "</h3><p class=\"muted\">" + (ph === "completed" ? esc(p.firstName) + " has finished the course. Thank you for all your work." : "No more patch. The " + D.FILTERS[p.consolidation.filter] + " on the glasses does the job now. There is nothing to time.") + "</p></div>";
      return h;
    }
    var rx = D.prescribedMinutes(p, t),
      done = D.loggedMinutes(p, t),
      pct = rx ? Math.round((done / rx) * 100) : 0,
      met = D.goalMet(p, t);
    var patched = p.amblyopicEye === "left" ? "right" : "left";
    var sessions = p.sessions.filter(function (s) {
      return s.date === t;
    });
    h += '<div class="card center">' + ring(pct, D.formatMinutes(done), "of " + D.formatMinutes(rx) + " today");
    h += '<p class="pill">' + regimeOf(p).label + "</p>";
    h += met
      ? '<p class="ok">Time done. ' + esc(p.firstName) + " can open today's gift.</p><button class=\"btn amber\" data-action=\"tab\" data-tab=\"rewards\">Go to the gift</button>"
      : '<p class="muted">' + D.formatMinutes(rx - done) + " to go. The timer will beep and flash when it is time to take the patch off.</p>";
    h += "</div>";
    h += '<div class="card"><h3>Which eye</h3>' + avatar(patched) + '<p class="muted small center">Cover ' + esc(p.firstName) + "'s <strong>" + patched + " eye</strong> (" + (patched === "right" ? "RE" : "LE") + "). The picture faces you, like your child does.</p></div>";
    h += '<div class="card" id="timer-card"><h3>Patch timer</h3>';
    if (st.timer.running) {
      h += '<div class="alarm" id="alarm" hidden><strong>Time is up!</strong><span>Take the patch off and press Stop.</span></div>';
      h += '<div class="timer" id="timer-readout">00:00</div><p class="muted small center">Activity: ' + esc(st.timer.activity) + "</p>";
      h += '<div class="row"><button class="btn danger" data-action="timer-stop">Stop and save</button><button class="btn ghost demo" data-action="timer-skip" title="Demo only">Demo: +1 hour</button></div>';
    } else {
      h += '<div class="chips">';
      Api.activities().slice(0, 6).forEach(function (a) {
        h += '<button class="chip ' + (st.timer.activity === a ? "on" : "") + '" data-action="pick-activity" data-value="' + esc(a) + '">' + esc(a) + "</button>";
      });
      h += '</div><button class="btn primary big" data-action="timer-start">' + (sessions.length ? "Patch back on" : "Start patching") + "</button>";
    }
    h += '<div class="row"><button class="btn ghost" data-action="open-modal" data-modal="hardday">Hard day?</button></div>';
    h += '<p class="muted small">Only the timer records patching time, so your clinician can rely on it.</p></div>';
    h += '<div class="card"><h3>Today\'s sessions</h3>';
    if (!sessions.length) h += '<p class="muted small">Nothing recorded yet today.</p>';
    sessions.forEach(function (s) {
      h += '<div class="li"><div><strong>' + D.formatMinutes(s.minutes) + "</strong><span>" + esc(s.activity || "No activity noted") + '</span></div><button class="link" data-action="del-session" data-id="' + s.id + '">Remove</button></div>';
    });
    p.dayReports
      .filter(function (r) {
        return r.date === t;
      })
      .forEach(function (r) {
        h += '<div class="li warn"><div><strong>' + REASONS[r.reason] + "</strong><span>" + esc(r.note || "Shared with your clinician") + "</span></div></div>";
      });
    return h + "</div>";
  }

  function rewards() {
    var p = Api.parentPatient(),
      t = Api.today();
    var patching = D.phase(p) === "patching";
    var met = D.goalMet(p, t),
      left = D.prescribedMinutes(p, t) - D.loggedMinutes(p, t);
    var h = '<div class="m-head kid">' + mascot(56) + "<div><h2>Hi " + esc(p.firstName) + "!</h2><span>Lynxi is proud of you</span></div></div>";
    h += '<div class="card center gift ' + (met ? "ready" : "") + '">';
    if (p.rewards.openedToday) {
      h += '<div class="sticker-big">' + (p.rewards.lastWon || []).join(" ") + "</div><h3>" + ((p.rewards.lastWon || []).length > 1 ? "Two new stickers for being so brave!" : "New sticker!") + "</h3><p>And today's treat: <strong>" + esc(p.rewards.treat) + "</strong></p>";
    } else if (met) {
      h += '<div class="giftbox shake">🎁</div><h3>Your gift is ready</h3><button class="btn amber big" data-action="open-gift">Open the gift</button>';
    } else if (patching) {
      h += '<div class="giftbox locked">🎁</div><h3>Gift of the day</h3><p class="muted">Keep your patch on for ' + D.formatMinutes(left) + " more and it opens.</p>";
      if (p.rewards.bonusToday) h += '<p class="pill amber">Brave bonus: two stickers today if you finish!</p>';
    } else {
      h += '<div class="giftbox">🌟</div><h3>No more patch!</h3><p class="muted">You kept all your stickers.</p>';
    }
    h += "</div>";
    if (patching) h += '<div class="card center"><div class="streak">' + D.streak(p, t) + '</div><p class="muted">days in a row</p></div>';
    h += '<div class="card soon"><h3>Lynxi games <em>coming soon</em></h3><p class="muted small">Games to play while the patch is on. Your clinician will choose the level that suits ' + esc(p.firstName) + ".</p><div class=\"tiers\"><span>Level 1</span><span>Level 2</span><span>Level 3</span></div></div>";
    h += '<div class="card"><h3>Sticker book (' + p.rewards.stickers.length + ')</h3><div class="stickers">';
    p.rewards.stickers.forEach(function (s) {
      h += "<span>" + s + "</span>";
    });
    for (var i = p.rewards.stickers.length; i < Math.ceil((p.rewards.stickers.length + 1) / 5) * 5; i++) h += '<span class="empty"></span>';
    return h + "</div></div>";
  }

  function progress() {
    var p = Api.parentPatient(),
      t = Api.today(),
      i,
      k,
      pct;
    var a5 = D.adherencePct(p, t),
      a28 = D.windowAdherencePct(p, t, 28),
      nc = D.nextControl(p, t);
    var h = '<div class="m-head"><div><h2>Progress</h2><span>How the patching is going</span></div></div>';
    h += '<div class="stats"><div><strong>' + (a5 === null ? "–" : a5 + "%") + "</strong><span>last " + D.RULES.adherenceWindowDays + " days</span></div><div><strong>" + (a28 === null ? "–" : a28 + "%") + "</strong><span>last 28 days</span></div><div><strong>" + D.streak(p, t) + "</strong><span>day streak</span></div></div>";
    h += '<div class="card"><h3>This week</h3><div class="bars">';
    for (i = 6; i >= 0; i--) {
      k = D.addDays(t, -i);
      var rx = D.prescribedMinutes(p, k),
        lg = D.loggedMinutes(p, k);
      pct = rx ? Math.min(100, Math.round((lg / rx) * 100)) : 0;
      h += '<div class="bar"><div class="fill ' + (pct >= 100 ? "full" : "") + '" style="height:' + Math.max(pct, 3) + '%"></div><em>' + "SMTWTFS".charAt(D.parseKey(k).getDay()) + "</em></div>";
    }
    h += '</div><p class="muted small">Full bar = the whole prescribed time was done.</p></div>';
    h += '<div class="card"><h3>Last 4 weeks</h3><div class="cal">';
    for (i = 27; i >= 0; i--) {
      k = D.addDays(t, -i);
      pct = D.dayAdherencePct(p, k);
      h += '<span class="' + (pct === null ? "none" : pct >= 100 ? "full" : pct >= 50 ? "part" : pct > 0 ? "low" : "zero") + '" title="' + D.formatDate(k) + '"></span>';
    }
    h += '</div><div class="legend"><span class="full"></span>Done<span class="part"></span>Half or more<span class="low"></span>A little<span class="zero"></span>None</div></div>';
    h += '<div class="card"><h3>Next control</h3><p>' + (nc ? "<strong>" + D.formatDate(nc.dueDate) + "</strong> (" + nc.label + " control) with " + esc(Api.clinician(p.clinicianId).name) : "All planned controls are done.") + '</p><p class="muted small">Your clinician sees the same patching record. Vision results are discussed at the visit, not shown here.</p></div>';
    return h;
  }

  function care() {
    var p = Api.parentPatient(),
      t = Api.today(),
      c = Api.clinician(p.clinicianId),
      pu = p.pendingUpdate,
      ph = D.phase(p);
    var patched = p.amblyopicEye === "left" ? "right" : "left";
    var h = '<div class="m-head"><div><h2>Care plan</h2><span>Set by your clinician</span></div></div>';
    if (pu && !pu.acknowledged)
      h += '<div class="card update"><h3>New instruction</h3><p><strong>' + (pu.regime ? D.REGIMES[pu.regime].label : "Consolidation phase") + "</strong>, from " + D.formatDate(pu.sentDate) + '.</p><p class="quote">' + esc(pu.message || "Your clinician has updated the patching plan.") + "<br><em>" + esc(pu.by) + '</em></p><button class="btn primary big" data-action="ack-update">I have read this</button></div>';
    h += '<div class="card"><h3>Where we are</h3><ol class="steps"><li class="' + (ph === "patching" ? "now" : "done") + '"><strong>Patching</strong><span>' + (ph === "patching" ? regimeOf(p).label + ", " + patched + " eye" : "Finished") + '</span></li><li class="' + (ph === "consolidation" ? "now" : ph === "completed" ? "done" : "") + '"><strong>Consolidation</strong><span>' + (p.consolidation ? D.FILTERS[p.consolidation.filter] + " on the glasses" : "A filter on the glasses replaces the patch") + '</span></li><li class="' + (ph === "completed" ? "done" : "") + '"><strong>Final control</strong><span>Vision check to close the treatment</span></li></ol></div>';
    if (ph === "patching") h += '<div class="card"><h3>Current prescription</h3><dl><dt>Regime</dt><dd>' + regimeOf(p).label + "</dd><dt>Daily time</dt><dd>" + D.formatMinutes(regimeOf(p).minutes) + "</dd><dt>Eye to cover</dt><dd>" + patched + " eye</dd><dt>Patch</dt><dd>" + esc(p.prescription.patchType) + "</dd><dt>Since</dt><dd>" + D.formatDate(p.prescription.startDate) + "</dd></dl>" + (p.prescription.note ? '<p class="quote">' + esc(p.prescription.note) + "</p>" : "") + "</div>";
    h += '<div class="card"><h3>Control visits</h3>';
    D.controls(p, t).forEach(function (k) {
      h += '<div class="li"><div><strong>' + k.label + "</strong><span>" + (k.visit ? "Done on " + D.formatDate(k.visit.date) : "Around " + D.formatDate(k.dueDate)) + '</span></div><span class="dot ' + k.state + '">' + { done: "Done", due: "Now", overdue: "Late", upcoming: "Planned" }[k.state] + "</span></div>";
    });
    h += "</div>";
    h += '<div class="card"><h3>Your clinician</h3><p><strong>' + esc(c.name) + "</strong><br>" + c.role + "<br>" + esc(Api.practice().name) + ", " + Api.practice().city + '</p><p class="muted small">Only your clinician can change the patching plan. Lynxi never changes it on its own.</p></div>';
    if (ph === "patching") {
      h += '<div class="card"><h3>Daily reminder</h3><div class="li"><div><strong>' + (p.reminders.enabled ? "On at " + p.reminders.time : "Off") + '</strong><span>A nudge to start patching</span></div><button class="toggle ' + (p.reminders.enabled ? "on" : "") + '" data-action="toggle-reminder" aria-label="Toggle reminder"><i></i></button></div></div>';
      h += '<div class="card"><h3>Today\'s treat</h3><p>' + esc(p.rewards.treat) + '</p><button class="btn ghost" data-action="open-modal" data-modal="treat">Change the treat</button></div>';
    }
    return h;
  }

  function modal(st) {
    var m = st.modal,
      p = Api.parentPatient(),
      body = "";
    if (m === "hardday") {
      body = '<h3>Hard day?</h3><p class="muted small">It happens. Tell your clinician what got in the way; it helps them help you.</p>';
      Object.keys(REASONS).forEach(function (k, i) {
        body += '<label class="radio"><input type="radio" name="f-reason" value="' + k + '"' + (i === 0 ? " checked" : "") + "> " + REASONS[k] + "</label>";
      });
      body += '<label>Note (optional)<input id="f-note" type="text" maxlength="120" placeholder="What happened?"></label><div class="row"><button class="btn ghost" data-action="close-modal">Cancel</button><button class="btn primary" data-action="save-hardday">Send</button></div>';
    } else if (m === "skin-advice") {
      body = "<h3>Sore skin: what helps</h3><p class=\"muted small\">Your clinician has been told. In the meantime, here is their advice:</p><ol class=\"tips\">" + SKIN_TIPS.map(function (x) { return "<li>" + esc(x) + "</li>"; }).join("") + '</ol><p class="muted small">If the skin is broken or does not improve, contact your clinician before patching again.</p><div class="row"><button class="btn primary" data-action="close-modal">Got it</button></div>';
    } else if (m === "refuse-bonus") {
      body = '<div class="center"><div class="giftbox">🦸</div></div><h3>Brave bonus unlocked</h3><p>Refusing happens to everyone. If ' + esc(p.firstName) + " finishes today's time, the gift holds <strong>two stickers</strong> instead of one.</p><p class=\"muted small\">Your clinician has been told, so you can talk about it at the next control.</p><div class=\"row\"><button class=\"btn primary\" data-action=\"close-modal\">Let's try again</button></div>";
    } else if (m === "treat") {
      body = '<h3>Today\'s treat</h3><p class="muted small">Something small you can give when the gift opens.</p><label>Treat<input id="f-treat" type="text" maxlength="60" value="' + esc(p.rewards.treat) + '"></label><div class="row"><button class="btn ghost" data-action="close-modal">Cancel</button><button class="btn primary" data-action="save-treat">Save</button></div>';
    } else return "";
    return '<div class="m-modal"><div class="sheet">' + body + "</div></div>";
  }

  function render(st) {
    var tabs = [
      ["today", "Today", "⏱️"],
      ["rewards", "Rewards", "🎁"],
      ["progress", "Progress", "📊"],
      ["care", "Care", "🩺"],
    ];
    var body = { today: today, rewards: rewards, progress: progress, care: care }[st.parentTab](st);
    var nav = tabs
      .map(function (t) {
        return '<button class="' + (st.parentTab === t[0] ? "on" : "") + '" data-action="tab" data-tab="' + t[0] + '"><i>' + t[2] + "</i>" + t[1] + "</button>";
      })
      .join("");
    return '<div class="phone" id="phone"><div class="notch"></div><div class="screen" id="m-screen">' + body + "</div>" + modal(st) + '<nav class="tabbar">' + nav + "</nav></div>";
  }

  root.LynxiParent = { render: render, REASONS: REASONS, mascot: mascot, esc: esc };
})(window);

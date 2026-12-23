/* Reads ?site=<domain>&deep_reset=1 safely using textContent only (zero innerHTML). */
(function () {
  "use strict";

  var params = new URLSearchParams(window.location.search);
  var rawSite = (params.get("site") || "unknown").trim();
  var site = rawSite.slice(0, 128) || "unknown";
  var deepReset = params.get("deep_reset") !== "0";

  var siteEl = document.getElementById("blocked-site");
  if (siteEl) {
    siteEl.textContent = "Blocked: " + site;
  }

  var resetEl = document.getElementById("deep-reset-status");
  if (resetEl) {
    if (deepReset) {
      resetEl.textContent = "Deep Focus Timer reset to 00:00";
      resetEl.classList.remove("is-hidden");
    } else {
      resetEl.classList.add("is-hidden");
    }
  }

  var roasts = [
    "Spandan is watching your Deep Focus timer burn to 00:00...",
    "Nice try. Spandan wrote this bolt to stay locked.",
    "Go back to studying before Spandan resets your streak again.",
    "Bro really tried to sneak past the bolt. Back to the books.",
    "Spandan didn't spend his night coding this so you could watch Reels.",
    "Your Deep Focus timer just vaporized. Was it worth it?",
    "Task failed successfully: you got caught by your own blocker."
  ];

  var roastEl = document.getElementById("roast-message");
  var index = 0;

  if (roastEl) {
    roastEl.textContent = roasts[0];
    window.setInterval(function () {
      index = (index + 1) % roasts.length;
      roastEl.textContent = roasts[index];
    }, 4000);
  }
})();

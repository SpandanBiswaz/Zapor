/* Handles the interactive domain block preview safely (CSP-compliant, textContent only). */
(function () {
  "use strict";

  var input = document.getElementById("demo-domain-input");
  var button = document.getElementById("demo-test-btn");
  var preview = document.getElementById("demo-preview-url");
  var chips = document.querySelectorAll(".preset-chip");

  function sanitizeDomain(value) {
    var trimmed = (value || "").trim().toLowerCase();
    trimmed = trimmed.replace(/^https?:\/\//, "").split(/[/?#]/)[0];
    return trimmed.slice(0, 128) || "youtube.com";
  }

  function buildBlockedPath(domain) {
    return "/blocked?site=" + encodeURIComponent(domain) + "&deep_reset=1";
  }

  function updatePreview() {
    if (!preview || !input) {
      return;
    }
    var domain = sanitizeDomain(input.value);
    preview.textContent = buildBlockedPath(domain);
  }

  function navigateToBlocked() {
    if (!input) {
      return;
    }
    var domain = sanitizeDomain(input.value);
    window.location.href = buildBlockedPath(domain);
  }

  if (input) {
    input.addEventListener("input", updatePreview);
    input.addEventListener("keydown", function (event) {
      if (event.key === "Enter") {
        event.preventDefault();
        navigateToBlocked();
      }
    });
  }

  if (button) {
    button.addEventListener("click", navigateToBlocked);
  }

  for (var i = 0; i < chips.length; i++) {
    chips[i].addEventListener("click", function () {
      var domain = this.getAttribute("data-domain") || "youtube.com";
      if (input) {
        input.value = domain;
        updatePreview();
        input.focus();
      }
    });
  }

  updatePreview();
})();

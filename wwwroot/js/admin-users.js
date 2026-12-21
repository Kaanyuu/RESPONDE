// Helpers for the admin user forms:
//  - show the team box only for the Responder role
//  - generate a strong password, and show/hide password fields
(function () {
  // ----- team field follows the role -----
  var roleSelect = document.querySelector("[data-role-select]");
  var teamField = document.querySelector("[data-team-field]");

  function syncTeam() {
    if (!teamField) return;
    var role = roleSelect
      ? roleSelect.value
      : (document.querySelector('input[type="hidden"][name="Role"]') || {})
          .value;
    teamField.hidden = role !== "Responder";
  }
  if (roleSelect) roleSelect.addEventListener("change", syncTeam);
  syncTeam();

  // ----- password tools (each form that has data-password-tools) -----
  function randomIndex(max) {
    var a = new Uint32Array(1);
    crypto.getRandomValues(a);
    return a[0] % max;
  }

  function generatePassword() {
    var lower = "abcdefghijkmnopqrstuvwxyz";
    var upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
    var digits = "23456789";
    var symbols = "!@#$%&*?";
    var all = lower + upper + digits + symbols;

    var chars = [
      lower[randomIndex(lower.length)],
      upper[randomIndex(upper.length)],
      digits[randomIndex(digits.length)],
      symbols[randomIndex(symbols.length)],
    ];
    while (chars.length < 12) chars.push(all[randomIndex(all.length)]);

    for (var i = chars.length - 1; i > 0; i--) {
      var j = randomIndex(i + 1);
      var t = chars[i];
      chars[i] = chars[j];
      chars[j] = t;
    }
    return chars.join("");
  }

  document.querySelectorAll("[data-password-tools]").forEach(function (form) {
    var inputs = form.querySelectorAll("[data-pw]");
    var gen = form.querySelector("[data-pw-generate]");
    var show = form.querySelector("[data-pw-show]");

    if (gen) {
      gen.addEventListener("click", function () {
        var pw = generatePassword();
        inputs.forEach(function (i) {
          i.value = pw;
        });
        if (show) {
          show.checked = true;
        }
        inputs.forEach(function (i) {
          i.type = "text";
        });
      });
    }

    if (show) {
      show.addEventListener("change", function () {
        inputs.forEach(function (i) {
          i.type = show.checked ? "text" : "password";
        });
      });
    }
  });
})();

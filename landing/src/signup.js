// The mailing list. Kit keeps the addresses, and emails each person a link to confirm
export function signup(form) {
  const input = form.elements.email_address, button = form.querySelector("button"), said = form.querySelector(".said");
  const say = (text, wrong) => { said.textContent = text; input.setAttribute("aria-invalid", Boolean(wrong)); };
  input.addEventListener("input", () => { if (said.textContent) say(""); });
  form.addEventListener("submit", async (e) => {
    e.preventDefault(); if (form.classList.contains("busy")) return;
    input.value = input.value.trim();
    if (!input.checkValidity()) { say(input.value ? "That address doesn\u2019t look right." : "Type your email address first.", true); return input.focus(); }
    const to = form.getAttribute("action"); if (!to) return say("The list isn\u2019t open yet. Please come back soon.");
    form.classList.add("busy"); button.textContent = "Joining\u2026";
    try {
      const answer = await (await fetch(to, { method: "POST", body: new FormData(form), headers: { Accept: "application/json" }, signal: AbortSignal.timeout(15000) })).json();
      // Kit sometimes wants to see that it's a person first
      if (answer.status === "quarantined" && answer.url) return void (location.href = answer.url);
      if (answer.status !== "success") throw new Error(answer.status);
      form.classList.add("sent"); say("Almost there. Click the link we just emailed you."); said.tabIndex = -1; said.focus({ preventScroll: true });
    } catch { say("That didn\u2019t go through. Please try again.", true); }
    form.classList.remove("busy"); button.textContent = "Join";
  });
}

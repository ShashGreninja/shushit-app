// Buttons that copy the text next to them. When the browser won't, the text is selected instead, ready for Ctrl+C
export function copying() {
  for (const button of document.querySelectorAll("[data-copy]")) {
    const text = document.getElementById(button.dataset.copy), label = button.textContent; let back;
    button.setAttribute("aria-live", "polite");
    button.addEventListener("click", async () => {
      let said = "Copied";
      try { await navigator.clipboard.writeText(text.textContent); } catch { getSelection().selectAllChildren(text); said = "Press Ctrl+C"; }
      button.textContent = said; button.removeAttribute("aria-label");
      clearTimeout(back); back = setTimeout(() => { button.textContent = label; button.setAttribute("aria-label", "Copy the command"); }, 2500);
    });
  }
}

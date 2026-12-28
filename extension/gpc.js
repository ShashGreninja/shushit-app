// The page's side of Global Privacy Control, the "don't sell or share my data" signal. gpc.json sends the header.
if (!navigator.globalPrivacyControl) {
  try { Object.defineProperty(Navigator.prototype, "globalPrivacyControl", { get: () => true, configurable: true, enumerable: true }); } catch { /* the browser has its own */ }
}

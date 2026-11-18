// What the customer waits for after the counter accepts the order. Stations are interchangeable, so only counts show.
export const title = "Order accepted: barista and kitchen";
export const state = (v) => {
  if (v.out.done) return "Order ready";
  if (v.stage === "split") return "Counter splits the order";
  const ready = Object.values(v.sent).filter((s) => s.st === "sent").length;
  return `Being prepared: ${ready} of 2 stations finished, ${v.got.length} ticket(s) at the counter`;
};
export const group = (v) => (v.out.done ? "Ready" : "Working");
export const colors = { Ready: "teal", Working: "blue" };
export const step = (action) =>
  ({ Split: "the counter sends each item to the barista or the kitchen", Run: "a station finishes its items", Deliver: "a ticket reaches the counter", Done: "done" })[action.replace(/\(.*$/, "")] ?? action;

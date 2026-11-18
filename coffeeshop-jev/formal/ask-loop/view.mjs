// Customer's view of one order conversation (POST /agui and POST /orders).
const n = (v) => (v.questions === 0 ? "" : ` (after question ${v.questions})`);
export const title = "Placing an order: the counter's questions";
export const state = (v) => {
  if (v.phase === "gate") return v.questions === 0 ? "Counter reads your message" : `Counter reads your answer${n(v)}`;
  if (v.phase === "extract") return `Counter works out your items${n(v)}`;
  if (v.phase === "waiting") return `Counter asks you question ${v.questions} of 2`;
  return { Completed: "Order placed", AskCap: "Order refused: still unclear", OffTopic: "Refused: not an order", MenuOrHistory: "Menu or past orders shown" }[v.outcome];
};
export const group = (v) => (v.phase !== "done" ? "Talking" : v.outcome === "Completed" ? "Placed" : v.outcome === "MenuOrHistory" ? "Info" : "Refused");
export const colors = { Talking: "blue", Placed: "teal", Info: "tan", Refused: "pink" };
export const step = (action, from, to) =>
  ({
    GateUnclear: to.outcome === "AskCap" ? "you are still unclear after two questions" : "the counter can't tell what you want",
    GateAccept: "the counter takes it as an order",
    GateOffTopic: "you ask for something that is not an order",
    GateShow: "you ask for the menu or your past orders",
    ExtractOk: "your items are on the menu",
    ExtractFails: to.outcome === "AskCap" ? "no item matches the menu, and you were already asked twice" : "no item matches the menu",
    Answer: "you answer",
    Done: "done",
  })[action];

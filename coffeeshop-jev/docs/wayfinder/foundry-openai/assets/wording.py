import json, time, urllib.request, urllib.parse
P = json.load(open('src/AppHost/appsettings.Development.json'))['Parameters']
MENU = "Cappuccino, Black coffee, Coffee with room, Espresso, Double espresso, Latte, Cake pop, Croissant, Muffin, Chocolate croissant, Chicken meatballs"
OLD = lambda latest: f"Is every item in the customer's latest request on the menu ({MENU})? History for context: {latest}"
NEW = f"The menu is: {MENU}. Is every food or drink item the customer asks for on this menu (ignoring quantities and plural forms)?"
MSGS = ["2 lattes and a muffin", "a cappuccino please", "a pizza and a latte", "one cheeseburger"]
EXPECT = [True, True, False, False]

def post(url, body, headers):
    req = urllib.request.Request(url, json.dumps(body).encode(), {"Content-Type": "application/json", **headers})
    try:
        with urllib.request.urlopen(req, timeout=60) as r: return json.load(r)
    except Exception as e: return {"err": str(e)[:120]}

def host(u): u = urllib.parse.urlparse(u); return f"{u.scheme}://{u.netloc}"

def systemone(name, path, header, model):
    url = P[f"decision-model-{name}-url"].rstrip('/')
    for suf in ["/" + path, "/providers/microsoft"]:
        if url.endswith(suf): url = url[:-len(suf)]
    key = P.get(f"decision-model-{name}-api-key", "")
    hdr = {header: key} if header else ({"Authorization": f"Bearer {key}"} if key else {})
    def ask(msg, instr, json_state):
        state = {"previous_messages": [], "latest_message": msg} if json_state else msg
        out = post(f"{url}/{path}", {"model": model, "state": state, "questions": {"on_menu": {"type": "noul", "instructions": instr}}}, hdr)
        a = out.get("answers", {}).get("on_menu") if isinstance(out.get("answers"), dict) else None
        return a.get("noul") if a else out.get("err") or "?"
    return ask

def decisions():
    key, model = P["decision-model-foundry-openai-api-key"], P["decision-model-foundry-openai-model"]
    url = host(P["decision-model-foundry-openai-url"]) + "/openai/v1/decisions"
    def ask(msg, instr, json_state):
        inp = json.dumps({"previous_messages": [], "latest_message": msg}) if json_state else msg
        out = post(url, {"model": model, "input": inp, "questions": [{"type": "predicate", "name": "on_menu", "instructions": instr}]}, {"api-key": key})
        a = (out.get("answers") or [{}])[0]
        return a.get("probability", a.get("type")) if a else out.get("err")
    return ask

providers = {
    "typesafe": systemone("typesafe", "v1/systemone", None, "jev-latest"),
    "microsoft": systemone("microsoft", "providers/microsoft/v1/systemone", "api-key", P.get("decision-model-microsoft-model") or "Microsoft-Decision-1"),
    "foundry-openai": decisions(),
}
print("cell = OLD/json-state | NEW/json-state | NEW/plain-text ; expected on-menu?")
for name, ask in providers.items():
    print(f"\n[{name}]")
    for msg, exp in zip(MSGS, EXPECT):
        cells = [ask(msg, OLD(msg), True), ask(msg, NEW, True), ask(msg, NEW, False)]
        fmt = lambda c: f"{c:.2f}" if isinstance(c, (int, float)) else str(c)[:18]
        print(f"  {msg:24} exp={'Y' if exp else 'N'}  " + " | ".join(fmt(c) for c in cells))

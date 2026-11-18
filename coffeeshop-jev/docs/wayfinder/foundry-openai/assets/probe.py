import json, sys, time, urllib.request, urllib.parse
p = json.load(open('src/AppHost/appsettings.Development.json'))['Parameters']
u = urllib.parse.urlparse(p['decision-model-foundry-openai-url'])
url = f"{u.scheme}://{u.hostname}/openai/v1/decisions"
key, model = p['decision-model-foundry-openai-api-key'], p['decision-model-foundry-openai-model']
def ask(inp, questions):
    body = json.dumps({"model": model, "input": inp, "questions": questions}).encode()
    req = urllib.request.Request(url, body, {"Content-Type": "application/json", "api-key": key})
    t = time.time()
    try:
        with urllib.request.urlopen(req, timeout=60) as r: out = json.load(r)
    except urllib.error.HTTPError as e: return {"status": e.code, "body": e.read().decode()[:400]}, time.time()-t
    return out, time.time()-t
if __name__ == "__main__":
    menu = "Cappuccino, Black coffee, Coffee with room, Espresso, Double espresso, Latte, Cake pop, Croissant, Muffin, Chocolate croissant, Chicken meatballs"
    variants = {
      "app (json state, history clause)": (json.dumps({"previous_messages": [], "latest_message": "2 lattes and a muffin"}),
            f"Is every item in the customer's latest request on the menu ({menu})? History for context: 2 lattes and a muffin"),
      "plain input, same instr": ("2 lattes and a muffin", f"Is every item in the customer's latest request on the menu ({menu})?"),
      "plain input, explicit": ("2 lattes and a muffin", f"The menu is: {menu}. Is every food or drink item the customer asks for on this menu (ignoring quantities and plural forms)?"),
    }
    for name, (inp, instr) in variants.items():
        out, dt = ask(inp, [{"type": "predicate", "name": "on_menu", "instructions": instr}])
        print(f"{name}: {json.dumps(out.get('answers', out))[:200]}  {dt:.1f}s")
    out, dt = ask("x", [{"type": "predicate", "name": "q", "instructions": "?"}][:0] or [{"type":"bogus","name":"q","instructions":"?"}])
    print("error shape:", json.dumps(out)[:300])

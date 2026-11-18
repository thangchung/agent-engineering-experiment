import sys; sys.path.insert(0, sys.argv[1])
import wording as w
V = {
 "NEW":    w.NEW,
 "STRICT": f"The menu is: {w.MENU}. Is every food or drink item the customer asks for on this menu? Ignore quantities and plural forms. If even one requested item is not on the menu, the answer is no.",
}
MSGS = w.MSGS + ["a latte and a croissant", "2 espressos, 1 burger"]
EXP = w.EXPECT + [True, False]
for pname in ["typesafe", "microsoft", "foundry-openai"]:
    ask = w.providers[pname]
    print(f"\n[{pname}]  3 runs each, json state")
    for vn, instr in V.items():
        for msg, exp in zip(MSGS, EXP):
            runs = [ask(msg, instr, True) for _ in range(3)]
            fmt = lambda c: f"{c:.2f}" if isinstance(c, (int, float)) else str(c)[:8]
            print(f"  {vn:6} {msg:26} exp={'Y' if exp else 'N'}  " + " ".join(fmt(r) for r in runs))

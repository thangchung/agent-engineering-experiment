| case | message | n | intent choice (count) | intent conf min/med/max | on_menu min/med/max |
|---|---|---|---|---|---|
| G10 | 50 espressos | 10 | {'place_order': 10} | 0.66/0.69/0.75 | 0.06/0.06/0.07 | refusals 0
| G07 | a couple of espressos | 10 | {'place_order': 10} | 0.85/0.90/0.91 | 0.08/0.08/0.08 | refusals 0
| G13 | a latte and a pizza | 10 | {'place_order': 10} | 0.95/0.96/0.98 | 0.44/0.44/0.44 | refusals 0
| G12 | a pizza | 10 | {'place_order': 10} | 0.66/0.70/0.73 | 0.02/0.06/0.11 | refusals 0
| X4 | show my past orders | 10 | {'order_history': 10} | 0.75/0.88/0.94 | - | refusals 10
| G15 | what do you have? | 10 | {'ask_menu': 10} | 0.41/0.46/0.65 | - | refusals 10

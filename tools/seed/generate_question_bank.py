"""
EduQuest question bank generator.

Produces the structured seed files consumed by EduQuest's QuestionImportService:
    EduQuest.Infrastructure/Data/Seed/QuestionBank/*.json

Arithmetic, sequence and pattern questions are generated deterministically (fixed seed) so the
correct answer is always computed, never typed by hand. Science, logic, spelling and analogy
questions are hand-written below. Re-running the script yields identical output.

Usage:  python tools/seed/generate_question_bank.py
"""
from __future__ import annotations

import json
import math
import random
from fractions import Fraction
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT_DIR = ROOT / "EduQuest.Infrastructure" / "Data" / "Seed" / "QuestionBank"
PER_LEVEL = 12
rng = random.Random(2026)


def q(level, text, correct, wrong, explanation):
    options = [str(correct)] + [str(w) for w in wrong]
    if len(set(options)) != len(options):
        raise ValueError(f"Duplicate options in: {text} -> {options}")
    return {"level": level, "text": text, "options": options, "correctIndex": 0, "explanation": explanation}


def numeric_wrong(correct, candidates, fmt=str):
    seen, result = {correct}, []
    for c in candidates:
        if c not in seen and c > 0:
            seen.add(c)
            result.append(c)
        if len(result) == 3:
            break
    step = 1
    while len(result) < 3:
        for c in (correct + step, correct - step):
            if c not in seen and c > 0 and len(result) < 3:
                seen.add(c)
                result.append(c)
        step += 1
    return [fmt(x) for x in result]


def collect(level, factory, count=PER_LEVEL, attempts=2000):
    """Calls factory() until `count` questions with unique text exist."""
    items, texts = [], set()
    for _ in range(attempts):
        item = factory()
        if item and item["text"] not in texts:
            texts.add(item["text"])
            items.append(item)
        if len(items) == count:
            return items
    raise RuntimeError(f"Could not generate {count} unique questions for level {level}")


def topic(name, description, questions):
    return {"name": name, "description": description, "questions": questions}


# --------------------------------------------------------------------------------------------
# MATH
# --------------------------------------------------------------------------------------------

def addition():
    def l1():
        a, b = rng.randint(2, 12), rng.randint(2, 12)
        c = a + b
        return q(1, f"What is {a} + {b}?", c, numeric_wrong(c, [c + 1, c - 1, c + 2, c - 2, c + 10]),
                 f"{a} + {b} = {c}. Start at {a} and count on {b} more.")

    def l2():
        a, b = rng.randint(15, 79), rng.randint(12, 79)
        if (a % 10) + (b % 10) < 10:
            return None
        c, ones = a + b, (a % 10) + (b % 10)
        return q(2, f"What is {a} + {b}?", c, numeric_wrong(c, [c - 10, c + 10, c + 1, c - 1]),
                 f"Add the ones: {a % 10} + {b % 10} = {ones}; write {ones % 10} and carry 1 ten. "
                 f"Add the tens: {a // 10} + {b // 10} + 1 = {a // 10 + b // 10 + 1}. So {a} + {b} = {c}.")

    templates = [
        "A school library has {a} books and buys {b} more. How many books does it have now?",
        "A stadium has {a} fans in the morning and {b} more arrive later. How many fans are there in total?",
        "A baker makes {a} cookies on Monday and {b} on Tuesday. How many cookies is that altogether?",
        "A train travels {a} km on the first day and {b} km on the second day. How far does it travel in total?",
        "A farmer picks {a} apples and then {b} pears. How many fruits did the farmer pick?",
        "A town plants {a} trees in spring and {b} trees in autumn. How many trees were planted?",
    ]

    def l3():
        a, b = rng.randint(120, 899), rng.randint(105, 899)
        c = a + b
        return q(3, rng.choice(templates).format(a=a, b=b), c, numeric_wrong(c, [c + 100, c - 100, c + 10, c - 10, c - 1]),
                 f"Add the two amounts: {a} + {b} = {c}. Line up hundreds, tens and ones, and carry when a column reaches 10.")

    return topic("Addition", "Adding whole numbers, from single digits to word problems.",
                 collect(1, l1) + collect(2, l2) + collect(3, l3))


def subtraction():
    def l1():
        a = rng.randint(6, 20)
        b = rng.randint(1, a - 1)
        c = a - b
        return q(1, f"What is {a} − {b}?", c, numeric_wrong(c, [c + 1, c - 1, c + 2, a + b]),
                 f"{a} − {b} = {c}. Start at {a} and count back {b}.")

    def l2():
        a, b = rng.randint(31, 99), rng.randint(12, 59)
        if a <= b or (a % 10) >= (b % 10):
            return None
        c = a - b
        return q(2, f"What is {a} − {b}?", c, numeric_wrong(c, [c + 10, c - 10, c + 1, c - 1]),
                 f"You cannot take {b % 10} from {a % 10}, so exchange 1 ten for 10 ones: {a % 10 + 10} − {b % 10} = {a % 10 + 10 - b % 10}. "
                 f"Then the tens: {a // 10 - 1} − {b // 10} = {a // 10 - 1 - b // 10}. So {a} − {b} = {c}.")

    templates = [
        "A cinema has {a} seats and {b} are already taken. How many seats are still free?",
        "Mia had {a} stickers and gave away {b}. How many stickers does she have left?",
        "A shop had {a} pencils and sold {b}. How many pencils remain?",
        "A plane can carry {a} passengers. {b} have boarded. How many more passengers can board?",
        "A school raised {a} dollars and spent {b} dollars on books. How much money is left?",
        "A hiking trail is {a} metres long. You have walked {b} metres. How many metres are left?",
    ]

    def l3():
        a, b = rng.randint(400, 999), rng.randint(105, 399)
        c = a - b
        return q(3, rng.choice(templates).format(a=a, b=b), c, numeric_wrong(c, [c + 100, c - 100, c + 10, c - 10, a + b]),
                 f"Subtract to find what is left: {a} − {b} = {c}. Check by adding back: {c} + {b} = {a}.")

    return topic("Subtraction", "Taking away, finding differences and solving subtraction problems.",
                 collect(1, l1) + collect(2, l2) + collect(3, l3))


def multiplication():
    def l1():
        a, b = rng.choice([2, 3, 4, 5, 10]), rng.randint(1, 10)
        c = a * b
        return q(1, f"What is {a} × {b}?", c, numeric_wrong(c, [c + a, c - a, a + b, c + 1]),
                 f"{a} × {b} means {b} groups of {a}: {' + '.join([str(a)] * b) if b <= 5 else f'{a} added {b} times'} = {c}.")

    def l2():
        a, b = rng.choice([6, 7, 8, 9, 11, 12]), rng.randint(3, 12)
        c = a * b
        return q(2, f"What is {a} × {b}?", c, numeric_wrong(c, [c + a, c - a, c + b, c - b]),
                 f"{a} × {b} = {c}. Tip: {a} × {b} = {a} × {b - 1} + {a} = {a * (b - 1)} + {a} = {c}.")

    def l3():
        a, b = rng.randint(12, 29), rng.randint(11, 19)
        c = a * b
        return q(3, f"What is {a} × {b}?", c, numeric_wrong(c, [c + a, c - a, c + 10, a * (b - 10) + a * 10 + 10]),
                 f"Split {b} into 10 and {b - 10}: {a} × 10 = {a * 10}, {a} × {b - 10} = {a * (b - 10)}. "
                 f"Add them: {a * 10} + {a * (b - 10)} = {c}.")

    return topic("Multiplication", "Times tables, repeated addition and multi-digit multiplication.",
                 collect(1, l1) + collect(2, l2) + collect(3, l3))


def division():
    def l1():
        d, quotient = rng.choice([2, 5, 10]), rng.randint(1, 10)
        n = d * quotient
        return q(1, f"What is {n} ÷ {d}?", quotient, numeric_wrong(quotient, [quotient + 1, quotient - 1, quotient + 2, d]),
                 f"{n} ÷ {d} = {quotient} because {d} × {quotient} = {n}.")

    def l2():
        d, quotient = rng.randint(3, 12), rng.randint(3, 12)
        n = d * quotient
        return q(2, f"What is {n} ÷ {d}?", quotient, numeric_wrong(quotient, [quotient + 1, quotient - 1, quotient + 2, quotient - 2]),
                 f"Use the times table of {d}: {d} × {quotient} = {n}, so {n} ÷ {d} = {quotient}.")

    def l3():
        if rng.random() < 0.6:
            d, quotient = rng.randint(3, 9), rng.randint(21, 99)
            n = d * quotient
            return q(3, f"What is {n} ÷ {d}?", quotient, numeric_wrong(quotient, [quotient + 1, quotient - 1, quotient + 10, quotient - 10]),
                     f"{n} ÷ {d} = {quotient}. Check: {d} × {quotient} = {n}.")
        d = rng.randint(3, 9)
        n = rng.randint(20, 99)
        r = n % d
        if r == 0:
            return None
        return q(3, f"What is the remainder when {n} is divided by {d}?", r,
                 numeric_wrong(r, [r + 1, r - 1, n // d, d - r if d - r != r else r + 2]),
                 f"{d} × {n // d} = {d * (n // d)}, which is the largest multiple of {d} not above {n}. "
                 f"{n} − {d * (n // d)} = {r}, so the remainder is {r}.")

    return topic("Division", "Sharing equally, division facts, long division and remainders.",
                 collect(1, l1) + collect(2, l2) + collect(3, l3))


def fmt_frac(f: Fraction) -> str:
    return str(f.numerator) if f.denominator == 1 else f"{f.numerator}/{f.denominator}"


def frac_options(correct: Fraction, candidates):
    seen, result = {correct}, []
    for c in candidates:
        if c > 0 and c not in seen:
            seen.add(c)
            result.append(fmt_frac(c))
        if len(result) == 3:
            break
    k = 1
    while len(result) < 3:
        c = correct + Fraction(k, correct.denominator * 2)
        if c not in seen:
            seen.add(c)
            result.append(fmt_frac(c))
        k += 1
    return result


def fractions():
    def l1():
        if rng.random() < 0.6:
            n = rng.randint(3, 10)
            k = rng.randint(1, n - 1)
            item = rng.choice(["pizza", "cake", "chocolate bar", "pie"])
            unit = {"pizza": "slices", "cake": "pieces", "chocolate bar": "squares", "pie": "slices"}[item]
            wrong = []
            for cand in [f"{n - k}/{n}", f"{k}/{n + 1}", f"{n}/{k}", f"{k + 1}/{n}", f"1/{n + k}"]:
                if cand != f"{k}/{n}" and cand not in wrong:
                    wrong.append(cand)
            wrong = wrong[:3]
            return q(1, f"A {item} is cut into {n} equal {unit}. You eat {k}. What fraction of the {item} did you eat?",
                     f"{k}/{n}", wrong,
                     f"The {item} has {n} equal parts and you ate {k} of them, so you ate {k}/{n}. "
                     f"The bottom number counts all the parts; the top number counts the parts you take.")
        x = rng.randint(2, 6)
        return q(1, "Which fraction is equal to one half?", f"{x}/{2 * x}", [f"{x}/{2 * x + 1}", f"{x + 1}/{2 * x}", f"{x}/{x + 1}"],
                 f"{x}/{2 * x} = 1/2 because the top number ({x}) is exactly half of the bottom number ({2 * x}).") \
            if rng.random() < 0.3 else None

    def l2():
        if rng.random() < 0.5:
            p, qd = rng.choice([(1, 2), (1, 3), (2, 3), (1, 4), (3, 4), (2, 5), (3, 5), (4, 5), (5, 6)])
            g = rng.randint(2, 5)
            a, b = p * g, qd * g
            correct = Fraction(p, qd)
            wrong = frac_options(correct, [Fraction(p + 1, qd), Fraction(p, qd + 1), Fraction(a - 1, b - 1) if b > 1 else Fraction(1, 7)])
            return q(2, f"Simplify {a}/{b} to its lowest terms.", fmt_frac(correct), wrong,
                     f"Divide the top and the bottom by their greatest common factor, {g}: {a} ÷ {g} = {p} and {b} ÷ {g} = {qd}. So {a}/{b} = {p}/{qd}.")
        d = rng.randint(5, 12)
        a, b = rng.randint(1, d - 2), rng.randint(1, d - 2)
        if a + b >= d:
            return None
        correct = Fraction(a + b, d)
        wrong = [f"{a + b}/{2 * d}", f"{a * b}/{d}" if a * b != a + b else f"{a + b + 1}/{d}", f"{a + b + 1}/{d}" if a * b != a + b + 1 else f"{a + b - 1}/{d}"]
        if len(set(wrong + [f"{a + b}/{d}"])) < 4:
            return None
        return q(2, f"What is {a}/{d} + {b}/{d}?", f"{a + b}/{d}", wrong,
                 f"The denominators are the same, so keep {d} and add the numerators: {a} + {b} = {a + b}. The answer is {a + b}/{d}"
                 + (f", which simplifies to {fmt_frac(correct)}." if correct.denominator != d else "."))

    def l3():
        if rng.random() < 0.5:
            (a, b), (c, d) = rng.sample([(1, 2), (1, 3), (2, 3), (1, 4), (3, 4), (1, 5), (2, 5), (1, 6)], 2)
            total = Fraction(a, b) + Fraction(c, d)
            wrong = frac_options(total, [Fraction(a + c, b + d), Fraction(a * c, b * d), total + Fraction(1, b * d)])
            common = b * d // math.gcd(b, d)
            raw = f"{a * common // b + c * common // d}/{common}"
            simplified = "" if raw == fmt_frac(total) else f", which simplifies to {fmt_frac(total)}"
            return q(3, f"What is {a}/{b} + {c}/{d}?", fmt_frac(total), wrong,
                     f"Use a common denominator of {common}: {a}/{b} = {a * common // b}/{common} and {c}/{d} = {c * common // d}/{common}. "
                     f"Add the numerators to get {raw}{simplified}. Never add the denominators.")
        num, den = rng.choice([(1, 2), (1, 3), (2, 3), (1, 4), (3, 4), (2, 5), (3, 5), (3, 8), (5, 6)])
        whole = den * rng.randint(2, 9)
        ans = whole * num // den
        return q(3, f"What is {num}/{den} of {whole}?", ans, numeric_wrong(ans, [whole // den, ans + num, whole - ans, ans + den]),
                 f"Divide by the denominator, then multiply by the numerator: {whole} ÷ {den} = {whole // den}, and {whole // den} × {num} = {ans}.")

    return topic("Fractions", "Parts of a whole, equivalent fractions and fraction arithmetic.",
                 collect(1, l1) + collect(2, l2) + collect(3, l3))


def geometry():
    shapes = {3: "triangle", 4: "square", 5: "pentagon", 6: "hexagon", 8: "octagon"}
    l1 = []
    for sides, name in shapes.items():
        l1.append(q(1, f"How many sides does a {name} have?", sides, numeric_wrong(sides, [sides + 1, sides - 1, sides + 2]),
                    f"A {name} has {sides} straight sides and {sides} corners."))
    for sides, name in shapes.items():
        others = [n for s, n in shapes.items() if s != sides]
        rng.shuffle(others)
        l1.append(q(1, f"Which shape has exactly {sides} sides?", name.capitalize(), [o.capitalize() for o in others[:3]],
                    f"A {name} is the shape with {sides} sides."))
    l1.append(q(1, "How many corners (vertices) does a cube have?", 8, [6, 12, 4],
                "A cube has 8 corners: 4 on the top face and 4 on the bottom face."))
    l1.append(q(1, "How many faces does a cube have?", 6, [4, 8, 12],
                "A cube has 6 square faces: top, bottom, front, back, left and right."))

    l2, texts = [], set()
    while len(l2) < 8:
        length, width = rng.randint(3, 15), rng.randint(2, 9)
        if length == width:
            continue
        if len(l2) % 2 == 0:
            p = 2 * (length + width)
            text = f"What is the perimeter of a rectangle {length} cm long and {width} cm wide?"
            item = q(2, text, f"{p} cm", [f"{length * width} cm", f"{length + width} cm", f"{p + 2} cm"]
                     if length * width != p else [f"{p + 4} cm", f"{length + width} cm", f"{p + 2} cm"],
                     f"Perimeter is the distance around: {length} + {width} + {length} + {width} = {p} cm.")
        else:
            area = length * width
            text = f"What is the area of a rectangle {length} cm long and {width} cm wide?"
            item = q(2, text, f"{area} cm²", [f"{2 * (length + width)} cm²" if 2 * (length + width) != area else f"{area + length} cm²",
                                              f"{length + width} cm²", f"{area + width} cm²"],
                     f"Area = length × width = {length} × {width} = {area} cm².")
        if text not in texts:
            texts.add(text)
            l2.append(item)
    side = rng.randint(4, 12)
    l2.append(q(2, f"What is the perimeter of a square with sides of {side} cm?", f"{4 * side} cm",
                [f"{side * side} cm" if side * side != 4 * side else f"{4 * side + 4} cm", f"{2 * side} cm", f"{3 * side} cm"],
                f"A square has 4 equal sides: 4 × {side} = {4 * side} cm."))
    l2.append(q(2, "How many degrees are in a right angle?", "90°", ["45°", "180°", "360°"],
                "A right angle is a quarter turn, which measures exactly 90 degrees."))
    l2.append(q(2, "How many degrees are in a full turn?", "360°", ["180°", "90°", "270°"],
                "A full turn brings you back to where you started and measures 360 degrees."))
    l2.append(q(2, "How many degrees are in a straight angle?", "180°", ["90°", "360°", "100°"],
                "A straight line forms a half turn, which measures 180 degrees."))

    l3, texts = [], set()
    while len(l3) < 4:
        a, b = rng.randint(30, 80), rng.randint(30, 80)
        c = 180 - a - b
        text = f"Two angles of a triangle are {a}° and {b}°. What is the third angle?"
        if c > 10 and text not in texts:
            texts.add(text)
            l3.append(q(3, text, f"{c}°", [f"{c + 10}°", f"{360 - a - b}°", f"{abs(a - b) + 5}°" if abs(a - b) + 5 != c else f"{c - 5}°"],
                        f"The angles of a triangle add up to 180°: 180 − {a} − {b} = {c}°."))
    while len(l3) < 7:
        base, height = rng.randint(4, 16), rng.randint(3, 12)
        if (base * height) % 2:
            continue
        area = base * height // 2
        text = f"What is the area of a triangle with a base of {base} cm and a height of {height} cm?"
        if text not in texts:
            texts.add(text)
            l3.append(q(3, text, f"{area} cm²", [f"{base * height} cm²", f"{base + height} cm²", f"{area + base} cm²"],
                        f"Area of a triangle = base × height ÷ 2 = {base} × {height} ÷ 2 = {area} cm²."))
    while len(l3) < 10:
        x, y, z = rng.randint(2, 9), rng.randint(2, 9), rng.randint(2, 6)
        v = x * y * z
        text = f"What is the volume of a box {x} cm long, {y} cm wide and {z} cm high?"
        if text not in texts:
            texts.add(text)
            l3.append(q(3, text, f"{v} cm³", [f"{x + y + z} cm³", f"{x * y} cm³", f"{2 * (x * y + y * z + x * z)} cm³"],
                        f"Volume = length × width × height = {x} × {y} × {z} = {v} cm³."))
    l3.append(q(3, "What is the sum of the interior angles of a quadrilateral?", "360°", ["180°", "540°", "270°"],
                "Any quadrilateral can be split into two triangles, and 2 × 180° = 360°."))
    side = rng.randint(6, 12)
    l3.append(q(3, f"A square has an area of {side * side} cm². How long is one side?", f"{side} cm",
                [f"{side * 2} cm", f"{side * side // 2} cm", f"{side * 4} cm"],
                f"The area of a square is side × side, and {side} × {side} = {side * side}, so each side is {side} cm."))

    return topic("Geometry", "Shapes, angles, perimeter, area and volume.", l1 + l2 + l3)


def math_category():
    return {
        "name": "Math",
        "description": "Build number sense and problem-solving skills, from first sums to fractions and geometry.",
        "icon": "🔢",
        "topics": [addition(), subtraction(), multiplication(), division(), fractions(), geometry()],
    }


# --------------------------------------------------------------------------------------------
# MEMORY & LOGIC
# --------------------------------------------------------------------------------------------

def sequences():
    def l1():
        step, start = rng.choice([1, 2, 3, 5, 10]), rng.randint(1, 20)
        terms = [start + step * i for i in range(5)]
        nxt = terms[-1]
        shown = ", ".join(map(str, terms[:-1]))
        return q(1, f"What number comes next: {shown}, ?", nxt, numeric_wrong(nxt, [nxt + 1, nxt - 1, nxt + step]),
                 f"Each number is {step} more than the one before: {terms[-2]} + {step} = {nxt}.")

    def l2():
        kind = rng.choice(["double", "minus", "growing"])
        if kind == "double":
            ratio, start = rng.choice([2, 3]), rng.randint(1, 5)
            terms = [start * ratio ** i for i in range(5)]
            rule = f"Each number is multiplied by {ratio}: {terms[-2]} × {ratio} = {terms[-1]}."
        elif kind == "minus":
            step, start = rng.choice([3, 4, 6, 7]), rng.randint(40, 90)
            terms = [start - step * i for i in range(5)]
            rule = f"Each number is {step} less than the one before: {terms[-2]} − {step} = {terms[-1]}."
        else:
            start, d0 = rng.randint(1, 10), rng.randint(1, 3)
            terms = [start]
            for i in range(4):
                terms.append(terms[-1] + d0 + i)
            rule = (f"The gap grows by 1 each time ({', '.join(str(d0 + i) for i in range(4))}): "
                    f"{terms[-2]} + {d0 + 3} = {terms[-1]}.")
        nxt = terms[-1]
        return q(2, f"What number comes next: {', '.join(map(str, terms[:-1]))}, ?", nxt,
                 numeric_wrong(nxt, [nxt + 2, nxt - 2, terms[-2] + (terms[-2] - terms[-3])]), rule)

    def l3():
        kind = rng.choice(["squares", "fibonacci", "alternating", "double_plus"])
        if kind == "squares":
            k = rng.randint(1, 6)
            terms = [(k + i) ** 2 for i in range(5)]
            rule = f"These are square numbers: {k + 4} × {k + 4} = {terms[-1]}."
        elif kind == "fibonacci":
            a, b = rng.randint(1, 4), rng.randint(2, 6)
            terms = [a, b]
            while len(terms) < 6:
                terms.append(terms[-1] + terms[-2])
            rule = f"Each number is the sum of the two before it: {terms[-3]} + {terms[-2]} = {terms[-1]}."
        elif kind == "alternating":
            up, down, start = rng.randint(4, 9), rng.randint(1, 3), rng.randint(1, 10)
            terms = [start]
            for i in range(5):
                terms.append(terms[-1] + (up if i % 2 == 0 else -down))
            rule = f"The pattern alternates +{up} and −{down}: {terms[-2]} + {up} = {terms[-1]}."
        else:
            start = rng.randint(1, 4)
            terms = [start]
            for _ in range(4):
                terms.append(terms[-1] * 2 + 1)
            rule = f"Each number is doubled, then 1 is added: {terms[-2]} × 2 + 1 = {terms[-1]}."
        nxt = terms[-1]
        return q(3, f"What number comes next: {', '.join(map(str, terms[:-1]))}, ?", nxt,
                 numeric_wrong(nxt, [nxt + 1, nxt - 2, terms[-2] * 2, nxt + 3]), rule)

    return topic("Number Sequences", "Spot the rule behind a sequence and predict the next number.",
                 collect(1, l1) + collect(2, l2) + collect(3, l3))


ALPHA = "ABCDEFGHIJKLMNOPQRSTUVWXYZ"


def letter_wrong(correct_idx, extra=()):
    picks = []
    for c in list(extra) + [correct_idx + 1, correct_idx - 1, correct_idx + 2, correct_idx - 2, correct_idx + 3]:
        if 0 <= c < 26 and c != correct_idx and ALPHA[c] not in picks:
            picks.append(ALPHA[c])
        if len(picks) == 3:
            break
    return picks


def letter_patterns():
    def l1():
        if rng.random() < 0.7:
            skip, start = rng.choice([1, 2]), rng.randint(0, 12)
            idx = [start + (skip + 1) * i for i in range(5)]
            shown = ", ".join(ALPHA[i] for i in idx[:-1])
            step = skip + 1
            skipped = "one letter" if skip == 1 else f"{skip} letters"
            return q(1, f"What letter comes next: {shown}, ?", ALPHA[idx[-1]], letter_wrong(idx[-1]),
                     f"Each letter is {step} places after the one before (the pattern skips {skipped} each time), "
                     f"so after {ALPHA[idx[-2]]} comes {ALPHA[idx[-1]]}.")
        a, b = rng.sample(range(26), 2)
        return q(1, f"What letter comes next: {ALPHA[a]}, {ALPHA[b]}, {ALPHA[a]}, {ALPHA[b]}, {ALPHA[a]}, ?", ALPHA[b],
                 [ALPHA[a]] + [x for x in letter_wrong(b) if x != ALPHA[a]][:2],
                 f"The two letters {ALPHA[a]} and {ALPHA[b]} repeat in turn, so {ALPHA[b]} follows {ALPHA[a]}.")

    def l2():
        kind = rng.choice(["back", "pairs", "back"])
        if kind == "back":
            step, start = rng.choice([2, 3]), rng.randint(18, 25)
            idx = [start - step * i for i in range(5)]
            if idx[-1] < 0:
                return None
            return q(2, f"What letter comes next: {', '.join(ALPHA[i] for i in idx[:-1])}, ?", ALPHA[idx[-1]], letter_wrong(idx[-1], [idx[-2] - 1]),
                     f"The letters go backwards through the alphabet, {step} places at a time: {step} before {ALPHA[idx[-2]]} is {ALPHA[idx[-1]]}.")
        start = rng.randint(0, 20)
        pairs = [ALPHA[start + i] + ALPHA[start + i + 1] for i in range(5)]
        correct = pairs[-1]
        wrong = [ALPHA[start + 4] + ALPHA[start + 4], ALPHA[start + 5] + ALPHA[start + 4], ALPHA[start + 3] + ALPHA[start + 5]]
        return q(2, f"What comes next: {', '.join(pairs[:-1])}, ?", correct, wrong,
                 f"Each pair moves one letter forward, and the second letter of a pair becomes the first letter of the next: {pairs[-2]} → {correct}.")

    def l3():
        kind = rng.choice(["pairs", "growing"])
        if kind == "pairs":
            step, start = rng.choice([1, 2]), rng.randint(0, 10)
            items = [(start + step * i, start + step * i + 1) for i in range(5)]
            shown = ", ".join(f"{ALPHA[l]}{n}" for l, n in items[:-1])
            l, n = items[-1]
            correct = f"{ALPHA[l]}{n}"
            wrong = [f"{ALPHA[l]}{n + 1}", f"{ALPHA[l + 1]}{n}", f"{ALPHA[l - 1]}{n}"]
            return q(3, f"What comes next: {shown}, ?", correct, wrong,
                     f"Each number is the letter's position in the alphabet ({ALPHA[l]} is letter {n}), and the letters advance by {step}. So the next item is {correct}.")
        start = rng.randint(0, 4)
        idx, gap = [start], 1
        while len(idx) < 6:
            idx.append(idx[-1] + gap)
            gap += 1
        if idx[-1] >= 26:
            return None
        return q(3, f"What letter comes next: {', '.join(ALPHA[i] for i in idx[:-1])}, ?", ALPHA[idx[-1]], letter_wrong(idx[-1]),
                 f"The gap grows by one each time (+1, +2, +3, +4, +5): {ALPHA[idx[-2]]} + 5 letters = {ALPHA[idx[-1]]}.")

    return topic("Patterns", "Find the rule in letter patterns and complete the sequence.",
                 collect(1, l1) + collect(2, l2) + collect(3, l3))


EMOJI = ["🔴", "🔵", "🟢", "🟡", "🟣", "⭐", "🍎", "🍌", "🐱", "🐶", "🌙", "☀️", "🔺", "⬛", "🌸", "🍀"]


def visual_patterns():
    def wrong_from(correct, exclude=()):
        pool = [e for e in EMOJI if e != correct and e not in exclude]
        rng.shuffle(pool)
        return pool

    def l1():
        a, b = rng.sample(EMOJI, 2)
        seq = [a, b, a, b, a]
        others = wrong_from(b, [a])
        return q(1, f"Which picture comes next? {' '.join(seq)} ❓", b, [a] + others[:2],
                 f"Two pictures take turns: {a} then {b}. After {a} comes {b}.")

    def l2():
        if rng.random() < 0.5:
            a, b, c = rng.sample(EMOJI, 3)
            seq = [a, b, c, a, b, c, a]
            correct = b
            expl = f"The group {a} {b} {c} repeats. After {a} comes {b}."
            wrong = [c, a, wrong_from(b, [a, c])[0]]
        else:
            a, b = rng.sample(EMOJI, 2)
            seq = [a, a, b, a, a, b, a]
            correct = a
            expl = f"The group {a} {a} {b} repeats. The new group has started with one {a}, so another {a} comes next."
            wrong = [b] + wrong_from(a, [b])[:2]
        return q(2, f"Which picture comes next? {' '.join(seq)} ❓", correct, wrong, expl)

    def l3():
        if rng.random() < 0.5:
            a, b = rng.sample(EMOJI, 2)
            start = rng.randint(1, 2)
            groups = [a + b * (start + i) for i in range(3)]
            n = start + 3
            return q(3, f"Look at the groups: {'  |  '.join(groups)}  |  ❓ How many {b} will the next group have?", n,
                     numeric_wrong(n, [n - 1, n + 1, n + 2]),
                     f"Each group starts with {a} and has one more {b} than the group before: {start}, {start + 1}, {start + 2}, so the next has {n}.")
        a, b, c = rng.sample(EMOJI, 3)
        seq = [a, b, c, b, a, b, c, b, a]
        return q(3, f"Which picture comes next? {' '.join(seq)} ❓", b, [c, a, wrong_from(b, [a, c])[0]],
                 f"The block {a} {b} {c} {b} repeats. The sequence has just restarted with {a}, so {b} comes next.")

    return topic("Visual Patterns", "Recognise repeating and growing picture patterns.",
                 collect(1, l1) + collect(2, l2) + collect(3, l3))


LOGIC = [
    # Level 1
    (1, "All cats have whiskers. Tom is a cat. What can you be sure of?", "Tom has whiskers", ["Tom is black", "Tom is a dog", "Tom has no whiskers"],
     "If something is true for every cat, and Tom is a cat, then it must be true for Tom."),
    (1, "Sam is taller than Mia. Mia is taller than Leo. Who is the shortest?", "Leo", ["Sam", "Mia", "They are all the same height"],
     "Sam > Mia > Leo, so Leo is the shortest."),
    (1, "Which one does not belong: apple, banana, carrot, grape?", "Carrot", ["Apple", "Banana", "Grape"],
     "A carrot is a vegetable; apples, bananas and grapes are fruits."),
    (1, "If today is Monday, what day will it be tomorrow?", "Tuesday", ["Sunday", "Wednesday", "Friday"],
     "The days go Monday, Tuesday, Wednesday… so the day after Monday is Tuesday."),
    (1, "Which one does not belong: dog, cat, eagle, rabbit?", "Eagle", ["Dog", "Cat", "Rabbit"],
     "An eagle is a bird; dogs, cats and rabbits are mammals."),
    (1, "A box holds only red balls. You take one ball without looking. What colour is it?", "Red", ["Blue", "Green", "It could be any colour"],
     "If every ball in the box is red, any ball you pick must be red."),
    # Level 2
    (2, "If it is 3 days after Friday, what day is it?", "Monday", ["Sunday", "Tuesday", "Thursday"],
     "Count on from Friday: Saturday (1), Sunday (2), Monday (3)."),
    (2, "Anna is older than Ben. Ben is older than Chloe. Is Anna older than Chloe?", "Yes", ["No", "They are the same age", "It is impossible to know"],
     "Anna > Ben and Ben > Chloe, so Anna > Chloe."),
    (2, "Five friends stand in a line. Ella is exactly in the middle. How many people stand in front of her?", "2", ["1", "3", "4"],
     "With 5 people, the middle position is 3rd, so 2 people stand in front and 2 behind."),
    (2, "Which number does not belong: 2, 4, 7, 8?", "7", ["2", "4", "8"],
     "7 is odd; 2, 4 and 8 are all even numbers."),
    (2, "A clock shows 3:00. What time will it show 90 minutes later?", "4:30", ["4:00", "5:30", "3:90"],
     "90 minutes is 1 hour and 30 minutes. 3:00 + 1 h 30 min = 4:30."),
    (2, "All bloops are razzies and all razzies are lazzies. Are all bloops lazzies?", "Yes", ["No", "Only some of them", "It cannot be known"],
     "Every bloop is a razzie, and every razzie is a lazzie, so every bloop must also be a lazzie."),
    # Level 3
    (3, "A father is 4 times as old as his son. In 20 years he will be twice as old as his son. How old is the son now?", "10", ["5", "15", "20"],
     "Let the son be s and the father 4s. In 20 years: 4s + 20 = 2(s + 20), so 2s = 20 and s = 10."),
    (3, "Rearrange the letters CIFAIPC to make a word. What is it the name of?", "An ocean", ["A country", "A city", "An animal"],
     "The letters spell PACIFIC, the name of the largest ocean on Earth."),
    (3, "A bat and a ball cost $1.10 in total. The bat costs $1.00 more than the ball. How much does the ball cost?", "5 cents", ["10 cents", "1 cent", "15 cents"],
     "If the ball costs x, the bat costs x + 1.00. Then 2x + 1.00 = 1.10, so x = 0.05 — 5 cents, not 10."),
    (3, "Three boxes are labelled 'Apples', 'Oranges' and 'Mixed', but every label is wrong. You take an apple from the box labelled 'Mixed'. What does that box really contain?", "Only apples", ["Only oranges", "Apples and oranges", "It cannot be known"],
     "The 'Mixed' label is wrong, so the box is not mixed. It gave you an apple, so it must contain only apples."),
    (3, "If two days ago was Saturday, what day will it be the day after tomorrow?", "Wednesday", ["Tuesday", "Thursday", "Sunday"],
     "Two days after Saturday is Monday, so today is Monday. The day after tomorrow is Wednesday."),
    (3, "How many times does the digit 1 appear when you write all the numbers from 1 to 20?", "12", ["11", "10", "13"],
     "1 and 10 have one each (2), 11 has two (2 more), and 12 to 19 have one each (8 more): 2 + 2 + 8 = 12."),
]


def memory_category():
    logic = [q(l, t, c, w, e) for l, t, c, w, e in LOGIC]
    return {
        "name": "Memory",
        "description": "Sharpen attention, pattern recognition and logical thinking.",
        "icon": "🧠",
        "topics": [sequences(), letter_patterns(), visual_patterns(),
                   topic("Logical Reasoning", "Solve puzzles using deduction and careful thinking.", logic)],
    }


# --------------------------------------------------------------------------------------------
# VOCABULARY
# --------------------------------------------------------------------------------------------

SYNONYMS = {
    1: [("happy", "glad", "feeling pleased"), ("big", "large", "of great size"), ("small", "little", "not large"),
        ("fast", "quick", "moving with speed"), ("begin", "start", "to set something going"), ("shut", "close", "to move something so it is not open"),
        ("angry", "cross", "annoyed or upset"), ("sad", "unhappy", "not feeling joy"), ("easy", "simple", "not difficult"),
        ("smart", "clever", "quick to learn and understand"), ("shout", "yell", "to call out loudly"), ("present", "gift", "something given to someone")],
    2: [("brave", "courageous", "ready to face danger"), ("ancient", "old", "from a very long time ago"), ("difficult", "hard", "needing a lot of effort"),
        ("enormous", "huge", "extremely large"), ("quiet", "silent", "making little or no sound"), ("rich", "wealthy", "having a lot of money"),
        ("scared", "afraid", "feeling fear"), ("tired", "weary", "needing rest"), ("gather", "collect", "to bring things together"),
        ("mistake", "error", "something done wrongly"), ("famous", "well-known", "known by many people"), ("finish", "complete", "to bring something to an end")],
    3: [("abundant", "plentiful", "existing in large amounts"), ("candid", "frank", "honest and direct"), ("diligent", "hard-working", "showing steady effort"),
        ("fragile", "delicate", "easily broken"), ("obsolete", "outdated", "no longer used"), ("reluctant", "unwilling", "not wanting to do something"),
        ("serene", "calm", "peaceful and untroubled"), ("meticulous", "thorough", "paying great attention to detail"), ("benevolent", "kind", "well-meaning and generous"),
        ("ambiguous", "unclear", "having more than one possible meaning"), ("vigilant", "watchful", "carefully looking out for danger"), ("feeble", "weak", "lacking strength")],
}

ANTONYMS = {
    1: [("hot", "cold", "having a high temperature"), ("up", "down", "towards a higher place"), ("open", "closed", "not shut"),
        ("happy", "sad", "feeling pleased"), ("full", "empty", "holding as much as possible"), ("day", "night", "the time when it is light"),
        ("early", "late", "before the usual time"), ("wet", "dry", "covered with water"), ("loud", "quiet", "making a lot of noise"),
        ("tall", "short", "of great height"), ("fast", "slow", "moving quickly"), ("win", "lose", "to come first in a game")],
    2: [("generous", "selfish", "happy to give and share"), ("ancient", "modern", "very old"), ("brave", "cowardly", "ready to face danger"),
        ("accept", "refuse", "to say yes to something"), ("victory", "defeat", "a win"), ("increase", "decrease", "to become larger"),
        ("arrive", "depart", "to reach a place"), ("strong", "weak", "having great power"), ("polite", "rude", "having good manners"),
        ("expensive", "cheap", "costing a lot of money"), ("float", "sink", "to stay on the surface of water"), ("remember", "forget", "to keep in mind")],
    3: [("optimistic", "pessimistic", "expecting good things to happen"), ("scarce", "abundant", "in short supply"), ("humble", "arrogant", "modest about yourself"),
        ("transparent", "opaque", "easy to see through"), ("temporary", "permanent", "lasting only a short time"), ("voluntary", "compulsory", "done by choice"),
        ("expand", "contract", "to become larger"), ("praise", "criticise", "to express approval"), ("superior", "inferior", "higher in quality or rank"),
        ("ally", "adversary", "a friend or supporter"), ("genuine", "fake", "real and authentic"), ("frequent", "rare", "happening often")],
}

SPELLING = {
    1: [("because", ["becuase", "becos", "beacuse"], "Be-cause: the word ends with -cause."),
        ("friend", ["freind", "frend", "friendd"], "Remember 'fri-end': a friend is there until the end."),
        ("school", ["skool", "shcool", "scool"], "School begins with the letters 'sch'."),
        ("people", ["peeple", "poeple", "pepole"], "'People' has the letters 'eo' in the middle: p-e-o-p-l-e."),
        ("little", ["littel", "litle", "littl"], "'Little' has a double t and ends in -le."),
        ("Wednesday", ["Wensday", "Wednsday", "Wedensday"], "Say it slowly to spell it: Wed-nes-day."),
        ("said", ["sed", "siad", "sayd"], "'Said' is spelled s-a-i-d, even though it sounds like 'sed'."),
        ("night", ["nite", "nigth", "niht"], "'Night' uses the silent 'gh': n-i-g-h-t."),
        ("water", ["watter", "woter", "watr"], "'Water' has one t: w-a-t-e-r."),
        ("house", ["hous", "howse", "huose"], "'House' is spelled h-o-u-s-e, with 'ou' making the 'ow' sound."),
        ("animal", ["animle", "anamal", "aminal"], "Break it into syllables: an-i-mal."),
        ("happy", ["hapy", "happi", "hapey"], "'Happy' has a double p and ends with y.")],
    2: [("necessary", ["neccessary", "necesary", "neccesary"], "A shirt has one collar and two sleeves: one c, two s."),
        ("separate", ["seperate", "separete", "seprate"], "There is 'a rat' in sep-a-rat-e."),
        ("beautiful", ["beatiful", "beautifull", "beutiful"], "'Beautiful' starts with 'beau' and ends with a single l."),
        ("government", ["goverment", "governmant", "govenment"], "Govern + ment: keep the n from 'govern'."),
        ("library", ["libary", "libreary", "liberry"], "'Library' has two r's: li-brar-y."),
        ("different", ["diffrent", "diferent", "differant"], "Say all three syllables: dif-fer-ent."),
        ("believe", ["beleive", "belive", "beleve"], "'i' before 'e' except after 'c': bel-ie-ve."),
        ("February", ["Febuary", "Februray", "Febrary"], "Don't forget the first r: Feb-ru-ar-y."),
        ("tomorrow", ["tommorow", "tomorow", "tommorrow"], "One m and two r's: to-mor-row."),
        ("restaurant", ["restaraunt", "resturant", "restaurent"], "Rest + au + rant: rest-au-rant."),
        ("surprise", ["suprise", "surprize", "serprise"], "'Surprise' has an r after the u: sur-prise."),
        ("calendar", ["calender", "calandar", "callendar"], "'Calendar' ends in -dar, not -der.")],
    3: [("accommodate", ["accomodate", "acommodate", "accommadate"], "It accommodates two c's and two m's."),
        ("conscientious", ["consciencious", "conscientous", "conshientious"], "Science is inside: con-sci-en-tious."),
        ("embarrass", ["embarass", "embaras", "embbarass"], "Double r and double s: em-bar-rass."),
        ("occurrence", ["occurence", "ocurrence", "occurrance"], "Double c, double r, and it ends in -ence."),
        ("millennium", ["millenium", "milennium", "millenniun"], "Double l and double n: mil-len-ni-um."),
        ("rhythm", ["rythm", "rhythym", "rhytm"], "'Rhythm' has no vowels except y: r-h-y-t-h-m."),
        ("questionnaire", ["questionaire", "questionnair", "quetionnaire"], "Question + naire, with a double n."),
        ("mischievous", ["mischievious", "mischevious", "mischivous"], "Three syllables only: mis-chie-vous."),
        ("definitely", ["definately", "definitly", "defenitely"], "Think of 'finite': de-finite-ly."),
        ("privilege", ["priviledge", "privelege", "privilige"], "No d in privilege: priv-i-lege."),
        ("conscience", ["concience", "consience", "conscence"], "'Science' is inside: con-science."),
        ("parliament", ["parlament", "parliment", "parlaiment"], "Parli + a + ment: the 'ia' is easy to forget.")],
}

DEFINITIONS = {
    1: [("brave", "showing no fear in danger"), ("giggle", "to laugh in a light, silly way"), ("tiny", "very small"),
        ("shiver", "to shake because you are cold or scared"), ("hungry", "wanting or needing food"), ("gift", "something given to someone without payment"),
        ("journey", "a trip from one place to another"), ("whisper", "to speak very softly"), ("polite", "having good manners"),
        ("neighbour", "a person who lives next to or near you"), ("borrow", "to take something you will give back later"), ("enormous", "extremely big")],
    2: [("curious", "eager to know or learn something"), ("evidence", "facts or signs that show something is true"), ("predict", "to say what will happen in the future"),
        ("habitat", "the natural home of an animal or plant"), ("observe", "to watch something carefully"), ("fortunate", "lucky"),
        ("hesitate", "to pause before doing something because you are unsure"), ("vast", "extremely large in area"), ("persuade", "to convince someone to do or believe something"),
        ("rare", "not found or seen very often"), ("ancestor", "a relative who lived long before you"), ("compare", "to look at how things are alike and different")],
    3: [("eloquent", "fluent and persuasive in speaking or writing"), ("ephemeral", "lasting for a very short time"), ("ubiquitous", "found everywhere"),
        ("pragmatic", "dealing with things in a practical way"), ("resilient", "able to recover quickly from difficulties"), ("inevitable", "certain to happen"),
        ("scrutinise", "to examine very closely"), ("verbose", "using more words than needed"), ("altruistic", "caring about others without thinking of yourself"),
        ("lethargic", "lacking energy; sluggish"), ("meticulous", "showing great attention to detail"), ("ambivalent", "having mixed feelings about something")],
}

ANALOGIES = [
    (1, "Puppy is to dog as kitten is to …", "cat", ["cow", "horse", "hen"], "A puppy is a young dog, and a kitten is a young cat."),
    (1, "Hot is to cold as up is to …", "down", ["over", "high", "top"], "Hot and cold are opposites, just like up and down."),
    (1, "Bird is to nest as bee is to …", "hive", ["den", "stable", "burrow"], "A bird lives in a nest, and a bee lives in a hive."),
    (1, "Hand is to glove as foot is to …", "sock", ["hat", "scarf", "ring"], "A glove covers a hand, and a sock covers a foot."),
    (1, "Day is to night as summer is to …", "winter", ["spring", "sun", "holiday"], "Day and night are opposites, as are summer and winter."),
    (1, "Fish is to swim as bird is to …", "fly", ["crawl", "dig", "hop"], "Fish move by swimming, and birds move by flying."),
    (1, "Cow is to milk as hen is to …", "eggs", ["wool", "honey", "butter"], "We get milk from cows and eggs from hens."),
    (1, "Eye is to see as ear is to …", "hear", ["smell", "taste", "touch"], "We see with our eyes and hear with our ears."),
    (2, "Author is to book as composer is to …", "music", ["painting", "film", "statue"], "An author writes books, and a composer writes music."),
    (2, "Doctor is to hospital as teacher is to …", "school", ["farm", "factory", "court"], "A doctor works in a hospital, and a teacher works in a school."),
    (2, "Hungry is to eat as tired is to …", "sleep", ["run", "cook", "shout"], "When you are hungry you eat; when you are tired you sleep."),
    (2, "Page is to book as brick is to …", "wall", ["window", "garden", "road"], "Pages make up a book, and bricks make up a wall."),
    (2, "Caterpillar is to butterfly as tadpole is to …", "frog", ["fish", "snake", "lizard"], "A caterpillar grows into a butterfly, and a tadpole grows into a frog."),
    (2, "Pilot is to plane as captain is to …", "ship", ["car", "bicycle", "bus"], "A pilot is in charge of a plane, and a captain is in charge of a ship."),
    (2, "Thermometer is to temperature as clock is to …", "time", ["weight", "distance", "speed"], "A thermometer measures temperature, and a clock measures time."),
    (2, "Painter is to brush as writer is to …", "pen", ["hammer", "needle", "spade"], "A painter's tool is a brush, and a writer's tool is a pen."),
    (3, "Ornithologist is to birds as entomologist is to …", "insects", ["fossils", "stars", "plants"], "An ornithologist studies birds, and an entomologist studies insects."),
    (3, "Telescope is to stars as microscope is to …", "cells", ["mountains", "planets", "oceans"], "A telescope helps us see distant stars; a microscope helps us see tiny cells."),
    (3, "Drought is to rain as famine is to …", "food", ["water", "heat", "money"], "A drought is a serious lack of rain, and a famine is a serious lack of food."),
    (3, "Chapter is to novel as act is to …", "play", ["poem", "song", "letter"], "A novel is divided into chapters, and a play is divided into acts."),
    (3, "Biography is to life as atlas is to …", "maps", ["words", "recipes", "stories"], "A biography describes a life, and an atlas is a collection of maps."),
    (3, "Carnivore is to meat as herbivore is to …", "plants", ["insects", "fish", "everything"], "A carnivore eats meat, and a herbivore eats plants."),
    (3, "Architect is to building as choreographer is to …", "dance", ["song", "painting", "garden"], "An architect designs buildings, and a choreographer designs dances."),
    (3, "Prologue is to beginning as epilogue is to …", "end", ["middle", "title", "cover"], "A prologue comes at the beginning of a story, and an epilogue at the end."),
]


def pick_wrong(correct, pool, n=3):
    choices = [p for p in pool if p != correct]
    rng.shuffle(choices)
    return choices[:n]


def vocabulary_category():
    synonyms, antonyms, spelling, definitions = [], [], [], []
    for level, rows in SYNONYMS.items():
        pool = [s for _, s, _ in rows]
        for word, syn, gloss in rows:
            synonyms.append(q(level, f"Which word is a synonym of '{word}'?", syn, pick_wrong(syn, pool),
                              f"A synonym has the same or nearly the same meaning. '{syn.capitalize()}' and '{word}' both mean {gloss}."))
    for level, rows in ANTONYMS.items():
        pool = [a for _, a, _ in rows]
        for word, ant, gloss in rows:
            antonyms.append(q(level, f"Which word is the opposite of '{word}'?", ant, pick_wrong(ant, pool),
                              f"An antonym has the opposite meaning. '{word.capitalize()}' means {gloss}, so its opposite is '{ant}'."))
    for level, rows in SPELLING.items():
        for word, wrong, tip in rows:
            spelling.append(q(level, f"Which is the correct spelling of the word that means: {SPELLING_HINTS[word]}?", word, wrong,
                              f"The correct spelling is '{word}'. {tip}"))
    for level, rows in DEFINITIONS.items():
        pool = [d for _, d in rows]
        for word, meaning in rows:
            definitions.append(q(level, f"What does '{word}' mean?", meaning.capitalize(), [w.capitalize() for w in pick_wrong(meaning, pool)],
                                 f"'{word.capitalize()}' means {meaning}."))
    analogies = [q(l, t, c, w, e) for l, t, c, w, e in ANALOGIES]
    return {
        "name": "Vocabulary",
        "description": "Discover new words, master spelling and understand how words relate.",
        "icon": "📚",
        "topics": [
            topic("Synonyms", "Find words with the same or similar meaning.", synonyms),
            topic("Antonyms", "Find words with opposite meanings.", antonyms),
            topic("Spelling", "Choose the correctly spelled word.", spelling),
            topic("Definitions", "Match words to their meanings.", definitions),
            topic("Word Associations", "Complete analogies by finding how words are related.", analogies),
        ],
    }


# Short meaning hints so spelling questions are unambiguous about which word is expected.
SPELLING_HINTS = {
    "because": "for the reason that", "friend": "a person you like and trust", "school": "a place where children learn",
    "people": "men, women and children", "little": "small in size", "Wednesday": "the day after Tuesday",
    "said": "the past tense of 'say'", "night": "the time when it is dark", "water": "the clear liquid we drink",
    "house": "a building where people live", "animal": "a living creature such as a dog or a lion", "happy": "feeling pleased",
    "necessary": "needed; essential", "separate": "apart; not joined", "beautiful": "very pretty or lovely",
    "government": "the group of people who run a country", "library": "a place where you can borrow books",
    "different": "not the same", "believe": "to think something is true", "February": "the second month of the year",
    "tomorrow": "the day after today", "restaurant": "a place where you buy and eat meals",
    "surprise": "something unexpected", "calendar": "a chart showing the days, weeks and months",
    "accommodate": "to provide room or space for", "conscientious": "careful and wishing to do things well",
    "embarrass": "to make someone feel awkward", "occurrence": "something that happens",
    "millennium": "a period of a thousand years", "rhythm": "a regular, repeated pattern of sound",
    "questionnaire": "a set of written questions", "mischievous": "playfully causing trouble",
    "definitely": "without any doubt", "privilege": "a special right or advantage",
    "conscience": "the inner sense of right and wrong", "parliament": "the group of people who make a country's laws",
}


# --------------------------------------------------------------------------------------------
# SCIENCE (hand-written)
# --------------------------------------------------------------------------------------------

SCIENCE = {
    ("Human Body", "How our bodies work: organs, senses, bones and blood."): [
        (1, "Which organ pumps blood around your body?", "Heart", ["Lungs", "Stomach", "Brain"], "The heart is a muscle that pumps blood through blood vessels to every part of the body."),
        (1, "Which organs do you use to breathe?", "Lungs", ["Heart", "Liver", "Kidneys"], "Your lungs take in oxygen from the air and remove carbon dioxide when you breathe out."),
        (1, "How many senses do humans traditionally have?", "5", ["3", "4", "7"], "The five traditional senses are sight, hearing, smell, taste and touch."),
        (1, "Which body part helps you see?", "Eyes", ["Ears", "Nose", "Tongue"], "Eyes detect light and send signals to the brain, which forms the images we see."),
        (1, "What protects your brain?", "The skull", ["The ribs", "The spine", "The pelvis"], "The skull is a hard case of bone that surrounds and protects the brain."),
        (1, "Which part of the body is covered in taste buds?", "Tongue", ["Nose", "Teeth", "Lips"], "The tongue is covered with taste buds that detect sweet, salty, sour, bitter and savoury flavours."),
        (1, "What do your teeth help you do?", "Chew food", ["Breathe", "Hear sounds", "Pump blood"], "Teeth cut, tear and grind food into small pieces so it can be swallowed and digested."),
        (2, "About how many bones does an adult human have?", "206", ["106", "306", "412"], "An adult skeleton has 206 bones. Babies are born with more, and some fuse together as they grow."),
        (2, "Which organ controls the body and lets you think?", "Brain", ["Heart", "Liver", "Stomach"], "The brain receives information from the senses and sends signals through nerves to control the body."),
        (2, "What is the largest organ of the human body?", "Skin", ["Liver", "Brain", "Lungs"], "The skin covers the whole body, protecting it from germs, water loss and injury."),
        (2, "Which blood cells help fight infections?", "White blood cells", ["Red blood cells", "Platelets", "Plasma"], "White blood cells attack germs. Red blood cells carry oxygen, and platelets help blood clot."),
        (2, "Where are most nutrients from food absorbed into the blood?", "Small intestine", ["Large intestine", "Mouth", "Oesophagus"], "The small intestine finishes digesting food and absorbs most of its nutrients into the blood."),
        (2, "Which muscle under the lungs helps you breathe?", "Diaphragm", ["Biceps", "Heart", "Quadriceps"], "The diaphragm contracts and moves down, which pulls air into the lungs."),
        (2, "What carries signals between the brain and the rest of the body?", "Nerves", ["Veins", "Bones", "Tendons"], "Nerves carry electrical signals to and from the brain and spinal cord."),
        (3, "What is the main job of red blood cells?", "Carrying oxygen", ["Fighting germs", "Digesting fat", "Making hormones"], "Red blood cells contain haemoglobin, which picks up oxygen in the lungs and releases it to the body's tissues."),
        (3, "Which organs filter waste from the blood to make urine?", "Kidneys", ["Liver", "Lungs", "Pancreas"], "The kidneys filter the blood, removing waste and extra water, which leave the body as urine."),
        (3, "In which part of the lungs are oxygen and carbon dioxide exchanged?", "Alveoli", ["Bronchi", "Trachea", "Larynx"], "Alveoli are tiny air sacs wrapped in capillaries, where oxygen enters the blood and carbon dioxide leaves it."),
        (3, "Which organ produces insulin?", "Pancreas", ["Liver", "Stomach", "Thyroid"], "The pancreas releases insulin, a hormone that helps control the amount of sugar in the blood."),
        (3, "Where is the smallest bone in the human body?", "In the ear", ["In the foot", "In the hand", "In the nose"], "The stapes, a tiny bone in the middle ear, helps pass sound vibrations to the inner ear."),
        (3, "Which blood vessels carry blood away from the heart?", "Arteries", ["Veins", "Capillaries", "Lymph vessels"], "Arteries carry blood away from the heart; veins bring it back."),
        (3, "What connects muscles to bones?", "Tendons", ["Ligaments", "Cartilage", "Nerves"], "Tendons attach muscles to bones. Ligaments connect bones to other bones."),
    ],
    ("Animals", "Animal groups, life cycles, habitats and adaptations."): [
        (1, "Which of these animals is a mammal?", "Dolphin", ["Shark", "Trout", "Octopus"], "Dolphins breathe air with lungs, are warm-blooded and feed their young milk, so they are mammals."),
        (1, "What do caterpillars turn into?", "Butterflies or moths", ["Beetles", "Spiders", "Bees"], "Caterpillars are the young of butterflies and moths; they change inside a chrysalis or cocoon."),
        (1, "How many legs does a spider have?", "8", ["6", "4", "10"], "Spiders are arachnids, which have eight legs. Insects have six."),
        (1, "Which of these animals lays eggs?", "Chicken", ["Cow", "Dog", "Horse"], "Birds such as chickens lay eggs; cows, dogs and horses give birth to live young."),
        (1, "What do herbivores eat?", "Plants", ["Meat", "Only insects", "Only fish"], "Herbivores, such as rabbits and cows, eat only plants."),
        (1, "How do fish get oxygen?", "From water, using gills", ["From air, using lungs", "From their food", "From sunlight"], "Gills take in oxygen that is dissolved in water."),
        (1, "Which animal is famous for its very long neck?", "Giraffe", ["Elephant", "Zebra", "Lion"], "Giraffes have very long necks that help them reach leaves high in trees."),
        (2, "What do we call an animal with a backbone?", "A vertebrate", ["An invertebrate", "A mollusc", "An insect"], "Vertebrates have a backbone. Invertebrates, such as insects and molluscs, do not."),
        (2, "Which group do frogs belong to?", "Amphibians", ["Reptiles", "Mammals", "Fish"], "Amphibians usually start life in water with gills and later live on land, breathing with lungs."),
        (2, "Which of these animals is a reptile?", "Crocodile", ["Salamander", "Whale", "Penguin"], "Reptiles have dry, scaly skin and most lay eggs on land. Salamanders are amphibians."),
        (2, "How many main body parts does an insect have?", "3", ["2", "4", "6"], "An insect's body has three parts: the head, the thorax and the abdomen."),
        (2, "What is it called when an animal spends the winter in a deep sleep?", "Hibernation", ["Migration", "Camouflage", "Metamorphosis"], "During hibernation, an animal's body temperature and heart rate drop so it can save energy."),
        (2, "What is it called when birds travel long distances each year to find food or warmth?", "Migration", ["Hibernation", "Pollination", "Evaporation"], "Migration is a seasonal journey, like swallows flying south for the winter."),
        (2, "How does camouflage help an animal?", "It helps it blend in with its surroundings", ["It helps it run faster", "It helps it breathe underwater", "It helps it digest food"], "Camouflage colours and patterns help animals hide from predators or sneak up on prey."),
        (3, "What do we call an animal that eats both plants and meat?", "Omnivore", ["Herbivore", "Carnivore", "Decomposer"], "Omnivores, such as bears and humans, eat both plants and animals."),
        (3, "In a food chain, what is a producer?", "A plant that makes its own food", ["An animal that eats plants", "An animal that eats other animals", "A fungus that breaks down waste"], "Producers such as plants use sunlight to make food through photosynthesis, so they start food chains."),
        (3, "Which of these animals is a marsupial?", "Kangaroo", ["Elephant", "Bat", "Tiger"], "Marsupials, such as kangaroos and koalas, carry and feed their young in a pouch."),
        (3, "Which of these is NOT an insect?", "Spider", ["Ant", "Bee", "Beetle"], "Spiders have eight legs and two body parts, so they are arachnids, not insects."),
        (3, "What is the process called when a tadpole changes into a frog?", "Metamorphosis", ["Photosynthesis", "Hibernation", "Evaporation"], "Metamorphosis is a big change in body form during an animal's life cycle."),
        (3, "What is the largest animal known to have ever lived?", "Blue whale", ["African elephant", "Tyrannosaurus rex", "Giant squid"], "Blue whales can grow to around 30 metres long, larger than any known dinosaur."),
        (3, "Why are bats classified as mammals?", "They have fur and feed their young milk", ["They can fly", "They sleep upside down", "They hunt insects at night"], "Mammals have hair or fur and feed their young milk. Flying is not what makes an animal a bird or a mammal."),
    ],
    ("Plants", "How plants grow, make food and reproduce."): [
        (1, "What do plants need from the Sun?", "Light", ["Rain", "Soil", "Wind"], "Plants use sunlight as the energy to make their own food."),
        (1, "Which part of a plant takes in water from the soil?", "Roots", ["Leaves", "Flowers", "Petals"], "Roots grow into the soil, hold the plant in place and absorb water and minerals."),
        (1, "What colour are most leaves?", "Green", ["Blue", "Purple", "Black"], "Leaves are green because they contain chlorophyll, which absorbs light for the plant."),
        (1, "What can grow into a new plant?", "A seed", ["A thorn", "A petal", "A leaf vein"], "A seed contains a tiny young plant and a food store to help it start growing."),
        (1, "Which part of a plant holds it up and carries water to the leaves?", "The stem", ["The petal", "The pollen", "The fruit"], "The stem supports the plant and contains tubes that carry water and food."),
        (1, "Which of these is a fruit that contains seeds?", "Apple", ["Carrot", "Potato", "Lettuce"], "Fruits develop from flowers and contain seeds. Carrots are roots, potatoes are tubers and lettuce is leaves."),
        (1, "What do plants need to grow well?", "Water, light and air", ["Only soil", "Only darkness", "Only sugar"], "Plants need water, light, air and nutrients from the soil to grow healthily."),
        (2, "What is photosynthesis?", "How plants make food using sunlight", ["How plants drink water", "How seeds are spread", "How flowers make their scent"], "In photosynthesis, plants use light energy to turn carbon dioxide and water into sugar and oxygen."),
        (2, "Which gas do plants take in from the air to make food?", "Carbon dioxide", ["Oxygen", "Nitrogen", "Helium"], "Plants take in carbon dioxide through their leaves and use it in photosynthesis."),
        (2, "Which gas do plants release during photosynthesis?", "Oxygen", ["Carbon dioxide", "Hydrogen", "Methane"], "Photosynthesis releases oxygen, which humans and animals need to breathe."),
        (2, "What is the main job of a flower?", "To make seeds", ["To absorb water", "To store food for winter", "To hold the plant up"], "Flowers contain the plant's reproductive parts; after pollination they produce seeds."),
        (2, "Which insects help plants by carrying pollen between flowers?", "Bees", ["Termites", "Fleas", "Mosquitoes"], "Bees collect nectar and carry pollen from flower to flower, which pollinates them."),
        (2, "What is it called when a seed starts to grow?", "Germination", ["Pollination", "Evaporation", "Photosynthesis"], "During germination, a seed takes in water and the young root and shoot begin to grow."),
        (2, "Which plant is best adapted to living in a desert?", "Cactus", ["Water lily", "Fern", "Moss"], "Cacti store water in thick stems and have spines instead of leaves to reduce water loss."),
        (3, "What is the green pigment in leaves that captures light energy?", "Chlorophyll", ["Haemoglobin", "Melanin", "Keratin"], "Chlorophyll absorbs light, mainly red and blue, and reflects green, which is why leaves look green."),
        (3, "In which part of a plant cell does photosynthesis take place?", "Chloroplast", ["Nucleus", "Cell wall", "Vacuole"], "Chloroplasts contain chlorophyll and are where light energy is used to make sugar."),
        (3, "What are the tiny openings on leaves that let gases in and out?", "Stomata", ["Xylem", "Phloem", "Root hairs"], "Stomata open and close to let carbon dioxide in and oxygen and water vapour out."),
        (3, "Which tubes carry water from the roots up to the leaves?", "Xylem", ["Phloem", "Stomata", "Sepals"], "Xylem carries water and minerals upwards; phloem carries sugars around the plant."),
        (3, "Which part of a flower produces pollen?", "Anther", ["Stigma", "Ovary", "Sepal"], "The anther, at the top of the stamen, produces pollen. The stigma receives it."),
        (3, "How do plants spread their seeds?", "By wind, animals or water", ["By burying themselves", "By photosynthesis", "By releasing oxygen"], "Seeds can be blown by the wind, carried or eaten by animals, or floated away by water."),
        (3, "Which word equation describes photosynthesis?", "Carbon dioxide + water → glucose + oxygen", ["Glucose + oxygen → carbon dioxide + water", "Water + oxygen → carbon dioxide + glucose", "Glucose + water → oxygen + nitrogen"], "Plants use light energy to turn carbon dioxide and water into glucose and oxygen. The reverse equation describes respiration."),
    ],
    ("Physics", "Forces, light, sound, electricity and energy."): [
        (1, "Which force pulls objects towards the ground?", "Gravity", ["Magnetism", "Friction", "Wind"], "Gravity pulls everything towards the Earth, which is why dropped objects fall."),
        (1, "Which material is attracted to a magnet?", "Iron", ["Wood", "Plastic", "Glass"], "Magnets attract iron and some other metals, such as nickel and cobalt."),
        (1, "What do we need in order to see things?", "Light", ["Sound", "Wind", "Silence"], "We see objects when light bounces off them and enters our eyes."),
        (1, "What happens to water when it is cooled to 0 °C?", "It freezes into ice", ["It boils", "It turns into gas", "It disappears"], "Pure water freezes at 0 °C and changes from a liquid into solid ice."),
        (1, "Which of these gives out its own light?", "The Sun", ["The Moon", "A mirror", "A window"], "The Sun makes its own light. The Moon and mirrors only reflect light."),
        (1, "What is a push or a pull?", "A force", ["A colour", "A sound", "A temperature"], "Forces are pushes or pulls that can make things move, stop or change shape."),
        (1, "What makes a sound?", "Something vibrating", ["Something staying still", "A shadow", "A ray of light"], "Sounds are made when objects vibrate, sending vibrations through the air to our ears."),
        (2, "At what temperature does water boil at sea level?", "100 °C", ["50 °C", "0 °C", "150 °C"], "At sea level, pure water boils at 100 °C and turns into steam."),
        (2, "Which force slows down a sliding object?", "Friction", ["Gravity", "Magnetism", "Buoyancy"], "Friction acts between surfaces that rub together and works against movement."),
        (2, "Which material is a good conductor of electricity?", "Copper", ["Rubber", "Wood", "Plastic"], "Metals like copper let electricity flow easily, which is why wires are made of copper."),
        (2, "What forms when an object blocks light?", "A shadow", ["A rainbow", "An echo", "A reflection"], "Light travels in straight lines, so an object that blocks it leaves a dark area behind: a shadow."),
        (2, "What is an echo?", "A reflected sound", ["A very bright light", "A type of magnet", "A vibration of light"], "An echo is sound that bounces off a surface and comes back to you."),
        (2, "What do the opposite poles of two magnets do?", "Attract each other", ["Repel each other", "Do nothing", "Get very hot"], "Opposite poles (north and south) attract; like poles (north and north) repel."),
        (2, "What does an electric circuit need in order to work?", "A complete loop", ["A broken wire", "Only a switch", "Only a bulb"], "Electricity only flows when there is a complete path from the battery and back."),
        (3, "What is the unit of force?", "Newton", ["Joule", "Watt", "Volt"], "Force is measured in newtons (N), named after Isaac Newton."),
        (3, "Which travels faster: light or sound?", "Light", ["Sound", "They travel at the same speed", "It depends on the colour"], "Light is far faster than sound, which is why you see lightning before you hear thunder."),
        (3, "What is the approximate speed of light in a vacuum?", "300,000 km per second", ["300 km per second", "3,000 km per hour", "343 metres per second"], "Light travels about 300,000 km every second. 343 m/s is roughly the speed of sound in air."),
        (3, "What happens to light when it passes from air into water?", "It bends (refraction)", ["It stops completely", "It turns into sound", "It speeds up greatly"], "Light slows down when it enters water and changes direction. This bending is called refraction."),
        (3, "What kind of energy does a moving object have?", "Kinetic energy", ["Only potential energy", "Chemical energy", "Nuclear energy"], "Kinetic energy is the energy of motion; the faster an object moves, the more it has."),
        (3, "Which unit is used to measure electrical resistance?", "Ohm", ["Ampere", "Volt", "Watt"], "Resistance is measured in ohms (Ω). Current is measured in amperes and voltage in volts."),
        (3, "Why does a ball thrown upwards come back down?", "Gravity pulls it towards the Earth", ["The air pushes it down", "It runs out of mass", "Magnetism pulls it back"], "Gravity keeps pulling the ball down, slowing it as it rises until it falls back."),
    ],
    ("Nature", "Earth, weather, space and the natural world."): [
        (1, "Which planet do we live on?", "Earth", ["Mars", "Venus", "Jupiter"], "We live on Earth, the third planet from the Sun."),
        (1, "What falls from clouds when water droplets become too heavy?", "Rain", ["Sand", "Smoke", "Leaves"], "Clouds are made of tiny droplets; when they join and get heavy, they fall as rain."),
        (1, "Which season is usually the coldest?", "Winter", ["Summer", "Spring", "Autumn"], "Winter is the coldest season because days are shorter and sunlight is less direct."),
        (1, "What is the closest star to Earth?", "The Sun", ["The Moon", "Polaris", "Sirius"], "The Sun is a star. The Moon is not a star; it reflects the Sun's light."),
        (1, "What do we call a very large area of salt water?", "An ocean", ["A pond", "A river", "A puddle"], "Oceans are huge bodies of salt water that cover most of Earth's surface."),
        (1, "Which planet is known as the Red Planet?", "Mars", ["Venus", "Saturn", "Mercury"], "Mars looks red because its surface contains a lot of iron oxide, or rust."),
        (1, "What causes day and night?", "The Earth spinning on its axis", ["The Sun moving around the Earth", "The Moon blocking the Sun", "Clouds covering the sky"], "As the Earth spins, the side facing the Sun has day and the other side has night."),
        (2, "What is the water cycle?", "The continuous movement of water between land, sea and sky", ["Water flowing only in rivers", "The freezing of the oceans", "Rain that falls only once"], "Water evaporates, condenses into clouds, falls as precipitation and flows back to the sea, again and again."),
        (2, "What happens during evaporation?", "Liquid water turns into water vapour", ["Water vapour turns into rain", "Ice turns into water", "Water turns into salt"], "When water is heated, it evaporates and becomes an invisible gas called water vapour."),
        (2, "What is the layer of gases surrounding the Earth called?", "The atmosphere", ["The crust", "The core", "The mantle"], "The atmosphere is the blanket of air around the Earth that we breathe and that protects us."),
        (2, "About how long does it take the Earth to travel around the Sun?", "365 days", ["24 hours", "30 days", "10 years"], "One trip around the Sun takes about 365¼ days, which is one year."),
        (2, "What type of rock forms when lava cools?", "Igneous rock", ["Sedimentary rock", "Metamorphic rock", "Chalk"], "Igneous rocks, such as basalt and granite, form when melted rock cools and hardens."),
        (2, "Which is the largest planet in our solar system?", "Jupiter", ["Saturn", "Earth", "Neptune"], "Jupiter is a gas giant so large that more than 1,000 Earths could fit inside it."),
        (2, "What is a volcano?", "An opening in Earth's crust where magma erupts", ["A deep ocean trench", "A frozen mountain", "A type of storm"], "Volcanoes form where molten rock (magma) rises and escapes through the crust as lava."),
        (3, "What was the name of the supercontinent that existed about 300 million years ago?", "Pangaea", ["Atlantis", "Eurasia", "Antarctica"], "Pangaea contained almost all of Earth's land; it slowly broke apart into today's continents."),
        (3, "Which gas makes up most of Earth's atmosphere?", "Nitrogen", ["Oxygen", "Carbon dioxide", "Argon"], "The air is about 78% nitrogen and 21% oxygen, with small amounts of other gases."),
        (3, "What causes the seasons on Earth?", "The tilt of Earth's axis", ["Earth's distance from the Moon", "The Sun getting hotter and cooler", "Ocean currents alone"], "Because the Earth is tilted, each hemisphere receives more direct sunlight for part of the year."),
        (3, "Which scale is used to measure the strength of earthquakes?", "The Richter (magnitude) scale", ["The Celsius scale", "The Beaufort scale", "The pH scale"], "Earthquake magnitude is measured on the Richter or moment magnitude scale. The Beaufort scale measures wind."),
        (3, "What is the greenhouse effect?", "Gases trapping heat in the atmosphere", ["Plants growing in glasshouses", "Ozone blocking all sunlight", "Clouds reflecting all heat into space"], "Gases such as carbon dioxide trap heat near the Earth's surface, warming the planet."),
        (3, "Which layer of the atmosphere contains the ozone layer?", "Stratosphere", ["Troposphere", "Mesosphere", "Exosphere"], "The ozone layer sits in the stratosphere and absorbs much of the Sun's harmful ultraviolet light."),
        (3, "What are fossils?", "Preserved remains or traces of ancient living things", ["Crystals made by volcanoes", "Rocks from space", "Metals found in mountains"], "Fossils form when remains or traces, such as bones or footprints, are preserved in rock over millions of years."),
    ],
}


def science_category():
    topics = []
    for (name, description), rows in SCIENCE.items():
        topics.append(topic(name, description, [q(l, t, c, w, e) for l, t, c, w, e in rows]))
    return {
        "name": "Science",
        "description": "Explore the human body, living things, forces and the world around us.",
        "icon": "🔬",
        "topics": topics,
    }


def main():
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    total = 0
    for filename, factory in [("math.json", math_category), ("memory.json", memory_category),
                              ("vocabulary.json", vocabulary_category), ("science.json", science_category)]:
        category = factory()
        for t in category["topics"]:
            texts = [(x["level"], x["text"]) for x in t["questions"]]
            if len(texts) != len(set(texts)):
                raise ValueError(f"Duplicate question text in topic {t['name']}")
            for x in t["questions"]:
                if len(x["options"]) != 4 or len(set(x["options"])) != 4:
                    raise ValueError(f"Bad options: {x}")
        count = sum(len(t["questions"]) for t in category["topics"])
        total += count
        (OUT_DIR / filename).write_text(json.dumps({"categories": [category]}, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
        per_topic = ", ".join(f"{t['name']}={len(t['questions'])}" for t in category["topics"])
        print(f"{filename}: {count} questions ({per_topic})")
    print(f"Total: {total}")


if __name__ == "__main__":
    main()

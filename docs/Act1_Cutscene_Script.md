# Act 1 cutscene: the old man's lesson

Transcribed from the client's 57 cutscene frames (`Cutscenes-20261213T164911Z-1-001.zip`, frames 1 to 57 in order).
A frame that shows the old man is his line; a frame with only the dialogue box is the player's.

**Pose** is the sprite to show for the old man's line, from `Art/Sprites/Characters/CHARACTERS_OLD_MAN`:
`OLD_MAN_CALM`, `OLD_MAN_SMILE` or `OLD_MAN_EXCITED` (the excited pose has the orange sparkle lines).
Frames 1, 7 and 13 also show a small thought puff beside his box in the original.

| # | Speaker | Pose | Line |
|---|---|---|---|
| 1 | Old man | CALM | Stay calm, young one. Those are creatures corrupted by the fragments of the Great Equation. |
| 2 | Player | | How do we defeat them? |
| 3 | Old man | SMILE | Their strength comes from the disorder surrounding them. Ordinary attacks may not be enough. |
| 4 | Player | | Then what should we do? |
| 5 | Old man | SMILE | Remember what I told you about the language of this kingdom? |
| 6 | Player | | Through magic, perhaps? |
| 7 | Old man | CALM | In a way, yes. But beneath that magic lies something much greater. |
| 8 | Old man | EXCITED | Mathematics! |
| 9 | Player | | Mathematics? How does that have anything to do with this kingdom? |
| 10 | Old man | EXCITED | Mathematics is the foundation of everything here. Even these creatures are bound by its rules. |
| 11 | Player | | You mean we can use mathematics to fight them? |
| 12 | Old man | SMILE | Precisely. But first, you must learn to understand the language of their magic. |
| 13 | Old man | CALM | Then let us begin with the basics. |
| 14 | Old man | SMILE | Mathematics can be expressed not only through numbers and symbols but also through words. |
| 15 | Old man | SMILE | We call these verbal phrases. |
| 16 | Old man | SMILE | First, we must understand the meaning of certain words. |
| 17 | Old man | SMILE | There are four fundamental operations in mathematics. |
| 18 | Old man | SMILE | Each has words that can help us identify what operation is being described. |
| 19 | Old man | EXCITED | **Addition (+)** Words such as sum, plus, increased by, and more than indicate addition. |
| 20 | Old man | EXCITED | **Subtraction (−)** Words such as difference, minus, decreased by, and less than indicate subtraction. |
| 21 | Old man | EXCITED | **Multiplication (×)** Words such as product, times, twice, and thrice indicate multiplication. |
| 22 | Old man | EXCITED | **Division (÷)** Words such as quotient, divided by, and ratio indicate division. |
| 23 | Old man | SMILE | Memorizing them helps, but understanding the entire phrase is far more important. |
| 24 | Old man | SMILE | Now, let us begin with something simple. |
| 25 | Old man | SMILE | Suppose I say, "the sum of a number and five." How would you express that mathematically? |
| 26 | Old man | SMILE | That's alright. Let us break it down. When we say sum, what operation comes to mind? |
| 27 | Old man | SMILE | Exactly! And since we do not know the number, let us represent it with a letter, say x. |
| 28 | Old man | EXCITED | Very good! You've just translated a verbal phrase into a mathematical expression. |
| 29 | Player | | Sir, now that I understand how to write expressions, how do I know what number they actually represent? |
| 30 | Old man | EXCITED | An excellent question! That brings us to another important skill: evaluating algebraic expressions. |
| 31 | Player | | Evaluating? |
| 32 | Old man | SMILE | Yes. It means finding the value of an expression by replacing its variables with given numbers. |
| 33 | Old man | SMILE | Take this expression, for example: **x + 5** |
| 34 | Old man | SMILE | Suppose I tell you that x = 3. What would you do? |
| 35 | Player | | Replace x with three? |
| 36 | Old man | SMILE | Exactly. Let us see. **x + 5 → 3 + 5 → = 8** |
| 37 | Player | | So the value of the expression is eight! |
| 38 | Old man | SMILE | Correct. This process is called substitution. |
| 39 | Player | | That seems simple enough. Is it always just a matter of replacing the letters? |
| 40 | Old man | SMILE | Substitution is only the first step. You must also know how to simplify what remains. |
| 41 | Old man | SMILE | Remember the order of operations. We follow PEMDAS: |
| 42 | Old man | SMILE | **Parentheses** |
| 43 | Old man | SMILE | **Exponents** |
| 44 | Old man | SMILE | **Multiplication and Division** |
| 45 | Old man | SMILE | **Addition and Subtraction** |
| 46 | Player | | So I cannot just solve from left to right? |
| 47 | Old man | SMILE | Not always. The order matters, especially when an expression contains several operations. |
| 48 | Old man | SMILE | Let me show you. **2x² + 3** Suppose x = 2 |
| 49 | Old man | SMILE | First, substitute the value. **2(2)² + 3** |
| 50 | Old man | SMILE | Calculate the exponent first. **2(4) + 3** |
| 51 | Old man | SMILE | Then calculate. **2(4) + 3 = 11** |
| 52 | Player | | I see! Following the correct order gives us the right answer. |
| 53 | Player | | Sir, I think I understand now. First, I translate the words into an expression. Then, when given a value for the variable, I substitute and simplify. |
| 54 | Old man | SMILE | You've learned well, young one. |
| 55 | Old man | SMILE | There are expressions that appear complicated at first glance, yet contain patterns that can make them much simpler. |
| 56 | Old man | SMILE | Perhaps, when the time comes, you'll learn to see those patterns yourself. |
| 57 | Old man | SMILE | We still have a long way to go. |

## Notes for building it

- **Bold** text is shown large or centred in the original box (headings, expressions). In the game, put math between
  `$…$` for TEXDraw, for example `$2x^2+3$` and `$2(2)^2+3$`.
- **Frames 25 to 27 skip the player's replies.** He asks how to write "the sum of a number and five", then says
  "That's alright" (so the player did not know), then asks which operation "sum" means and says "Exactly!". Those two
  replies are not in the frames: either the player answers them in the game, or the client meant them to be implied.
  Worth asking the client.
- Frame 50 starts with a lower-case "calculate" in the original; it is capitalised here.
- Frames 52 and 53 are two player lines in a row.

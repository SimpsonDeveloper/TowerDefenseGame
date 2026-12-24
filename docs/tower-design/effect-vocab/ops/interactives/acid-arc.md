# Op: Acid Arc

**Kind:** reactive chain (conditional on Corrode)
**Reacts to:** Corrode · **Bolt:** green

---

## Definition

A **green arc** that leaps from a corroded enemy to nearby **corroded** enemies, dealing
damage along the chain. Corrode is the conductor — the arc only jumps between enemies
that carry it, and reach grows with how much of the wave is corroded.

## Without a conductor

An arc that finds no conductor still **grounds** in the enemy that was hit: it does its own damage
there and leaves a little of its element's state behind. That state is what the next arc runs along,
so a tower with only this combo starts slowly instead of doing nothing.

## Interactive

Passes the interactive test (canonical definition:
`../../vocab-overview/overview.md` → *The interactive test*).

- Remove **Corrode** → nothing conducts; the arc grounds in one enemy.
- Remove **Acid Arc** → Corrode just DoTs each enemy alone; no chain.
- Together: Corrode becomes a conductive network only because the arc reads it ⇒ interactive.

## Open knobs
- Arc damage · jump count / reach · falloff per jump · does the arc scale with Corrode stacks.

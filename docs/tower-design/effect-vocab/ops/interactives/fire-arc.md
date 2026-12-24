# Op: Fire Arc

**Kind:** reactive chain (conditional on Burn)
**Reacts to:** Burn · **Bolt:** red

---

## Definition

A **red arc** that leaps from a burning enemy to nearby **burning** enemies, dealing
damage along the chain. Burn is the conductor — the arc only jumps between enemies that
carry it, and reach grows with how much of the wave is on fire.

## Without a conductor

An arc that finds no conductor still **grounds** in the enemy that was hit: it does its own damage
there and leaves a little of its element's state behind. That state is what the next arc runs along,
so a tower with only this combo starts slowly instead of doing nothing.

## Interactive

Passes the interactive test (canonical definition:
`../../vocab-overview/overview.md` → *The interactive test*).

- Remove **Burn** → nothing conducts; the arc grounds in one enemy.
- Remove **Fire Arc** → Burn just DoTs each enemy alone; no chain.
- Together: Burn becomes a conductive network only because the arc reads it ⇒ interactive.

## Open knobs
- Arc damage · jump count / reach · falloff per jump · does the arc scale with Burn stacks.

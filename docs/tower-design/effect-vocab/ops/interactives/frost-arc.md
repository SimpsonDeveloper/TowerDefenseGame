# Op: Frost Arc

**Kind:** reactive chain (conditional on Chill)
**Reacts to:** Chill · **Bolt:** blue

---

## Definition

A **blue arc** that leaps from a chilled enemy to nearby **chilled** enemies, dealing
damage along the chain. Chill is the conductor — the arc only jumps between enemies that
carry it, and reach grows with how much of the wave is chilled.

## Without a conductor

An arc that finds no conductor still **grounds** in the enemy that was hit: it does its own damage
there and leaves a little of its element's state behind. That state is what the next arc runs along,
so a tower with only this combo starts slowly instead of doing nothing.

## Interactive

Passes the interactive test (canonical definition:
`../../vocab-overview/overview.md` → *The interactive test*).

- Remove **Chill** → nothing conducts; the arc grounds in one enemy.
- Remove **Frost Arc** → Chill just slows each enemy alone; no chain.
- Together: Chill becomes a conductive network only because the arc reads it ⇒ interactive.

## Open knobs
- Arc damage · jump count / reach · falloff per jump · does the arc scale with Chill stacks.

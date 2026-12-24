# NØVA design system

A single visual language for the Windows application, website, documentation and repository.

## Brand character

**Quiet precision. Physical materials. Clear hierarchy.**

The supplied identity artwork is the visual reference: dark graphite, brushed metal, translucent glass, cool silver and a restrained white light source.

## Color tokens

| Token | Value | Use |
|---|---|---|
| Obsidian | `#171B20` | Main background |
| Graphite | `#20252B` | Raised surfaces |
| Slate | `#303841` | Secondary surfaces |
| Steel | `#65717C` | Borders and muted controls |
| Silver | `#B8C2CB` | Primary text and key outlines |
| Ice | `#F3F8FC` | High-emphasis text and focus |
| Signal | `#8FAFC5` | Restrained informational accent |

## Typography

- Display: a wide, heavy grotesk with extended proportions (evaluate **Barlow Condensed** or **Roboto Condensed**).
- Interface: **Inter** for clear, compact UI text.
- Technical values: **JetBrains Mono** for diagnostics and network details.
- Use strong weights and deliberate tracking for large titles; never stretch text with CSS transforms.

Font files and licenses must be reviewed before bundling. Provide system fallbacks.

## Iconography

Use one consistent family throughout the product: **Lucide**. Keep stroke width, optical size, corner treatment and alignment consistent. Avoid mixing icon packs, emoji, platform glyphs and decorative symbols.

## Surfaces and depth

- Dark layered surfaces with subtle silver borders.
- Glass effects only where they improve hierarchy; preserve contrast and readability.
- Soft shadows, restrained highlights and short transitions.
- No neon gradients, excessive glow, visual noise or oversized decorative controls.

## Interaction

- Motion communicates state changes, not decoration.
- Respect Windows reduced-motion preferences.
- Every icon-only control needs an accessible name and tooltip.
- Focus states must be visible and keyboard accessible.
- Security states use both iconography and text, never color alone.

## Repository presentation

GitHub README uses the same graphite/silver identity, restrained Shields badges, clear section hierarchy and no emoji. GitHub does not support arbitrary repository-wide CSS, so the presentation is built with supported Markdown, HTML and image assets.

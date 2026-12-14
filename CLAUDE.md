# Goal

The GUI is the picture of a machine that shows every mechanism of BTokenCore as it really runs, as far as the mechanism gives the user or the developer relevant information. Where simplifying or leaving out a mechanism reduces the machine's complexity, the machine may simplify it or skip it.

# Code conventions

- A virtual method returning Task whose base implementation does nothing is declared async with an empty body, as ServeInventoryToken in GetDataMessage: `protected virtual async Task ServeInventoryToken(Peer peer, Inventory inventory) { }`, never with `return Task.CompletedTask;`.
- In forms and panels, a field's label generally stands to the right of its field, so that the fields stay vertically aligned with each other.
- A form closes with an X button in its top right corner, never with a "Close" button.
- A setting that takes effect only after a restart of the node shows the user a hint saying so, as long as the setting differs from the one the node runs with.
- Every panel of the desktop window has the proportions of a typical smartphone screen in portrait, and its content scales with the panel, so that whatever fits a panel on the desktop fits every phone.

# Verification

- After every code change to BTokenGUI, whoever made it starts the real MainWindow headlessly, built into a scratch output folder, and checks that it starts without an exception. A test that shows only MiningView, or only part of it, misses start-up crashes, because the real start loads MiningView inside MainWindow in a different order.

# Graphics work

- Reto judges a graphics change by looking at the GUI and does not read Claude's report, so Claude answers a graphics change with just "Done" followed by about three words naming the change, such as "Done: gooseneck cable". When a change has a consequence Reto must know, such as a form that can no longer be opened, Claude shows it as a temporary red note at the affected spot in the GUI and removes the note once Reto has seen it.
- Every agent Claude starts or resumes for graphics work in BTokenGUI itself runs at xhigh effort; an agent working on a simulation runs at medium effort.
- Claude starts a fresh agent for every new drawing task and no longer resumes it once that task is complete, overriding the global rule of keeping an agent for a likely next task.
- When Claude passes a marked screenshot or sketch of Reto's to an agent, the agent first reports to Claude how it reads the marks and which sizes and positions it plans, and Claude checks that reading against Reto's words before the agent's drawing reaches Reto. Reason: an agent once read a hatching that covered only part of a face as covering all of it.
- A graphics agent implements only the one solution it finds best, unless Reto asks for variants. It shows Reto a preview render for approval before changing the repository only when Reto asks for a preview; otherwise it implements directly and Reto judges the result in the GUI.

# Rendering pitfalls

- Every TemplatedControl, such as an ItemsControl, a ContentControl or a control of our own like Block or the rail's TemplatedControl, clips whatever its content draws beyond its bounds, of any shape and kind, such as a shadow, a glow, a blur or a decoration that sticks out, because TemplatedControl sets ClipToBounds to True by default on the control itself, not on its template's Border or presenter, even when the control has a ControlTheme of its own. Before letting content draw outside its control's bounds, switch the clipping off by setting ClipToBounds to False on that control, as ThemeBlockchain and ThemeBlock in MiningView.axaml do, instead of extending the control with margins. A standalone ContentPresenter is no replacement for a ContentControl, because it makes its own DataContext the content, which breaks a binding of its Content to the surrounding DataContext.
- In MiningView.axaml, a RenderTransform that a style sets on a plain Panel has no effect, because the style Panel.exploding animates ScaleTransform.ScaleX, so Avalonia gives every Panel of the view a default transform that overrides the style's. A group of shapes whose transform a style sets is therefore a Canvas, not a Panel. A test render that loads only a part of the view misses this, so check such a transform in a render of the whole MiningView.
- A TemplatedControl placed inside the template of a ControlTheme whose TargetType is TemplatedControl takes that outer theme's template instead of its own Theme, so it draws the outer part a second time. Such a nested part is therefore an inline Canvas, not a TemplatedControl with its own Theme.
- Three-dimensional shapes follow the eye, not a strict projection: they look as seen from slightly above and to the right, like the blocks of ThemeBlock in MiningView.axaml, and where a strict projection would look wrong, a shape cheats. A shape along the rail stays parallel to it.
- A vertical cylinder, such as a tank, shows its horizontal circles as ellipses with semi-axes r and 0.2857 r. A lying cylinder along the rail, such as the TX pool in PanelTXPoolMiner of MiningView.axaml, has straight horizontal sides and shows its ends as slim vertical ellipses with semi-axes 0.2 r and r: its right end face as a full ellipse, its left end as the outer arc only, and every ring around it as its left half.
- The light comes from the upper right, toward the viewer. A face drawn with an opacity of an accent color takes the opacity of the blocks' faces: top faces 1, right faces 0.71, inner floors seen through glass 0.81, inner left walls 0.58 and inner back walls 0.35. Curved glass and metal brighten toward their right side, as BrushGlass in MiningView.axaml does, and a metal gradient across a shape puts its bright stop at 0.7. White highlight strokes sit on a shape's right side. Every drop shadow falls to the lower left: it is the shape's silhouette filled black at opacity 0.35 with a BlurEffect of radius 8, shifted 10 to the left and 10 down by Margin -10,10,10,-10.
- A graphical component has no border or only a very thin, realistic one.
- A flange seen from its back through a transparent surface shows its opening, so that it never looks like a dead end.
- Where shapes overlap, the nearer one is drawn on top. For shapes at the same height and depth, the one further right lies in front; on the rail, a newer block is drawn on top of the older one.

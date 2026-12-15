Payload browser test cases are disabled: `PayloadBrowser.Open` scans the whole payload directory and stalls `/tab.test`.

I need to make the following changes to the payload browser. Please prefer native Terraria UI elements over custom ones. https://docs.tmodloader.net/docs/stable/annotated.html
- The cursor can still interact with UI elements behind the window like the inventory, there must be a native way to block this input.
- Payload Panel Has number of issues:
    - The Project Name button asset has the wrong size.
    - When the rename button is pressed, it causes strange visual artifacts for a moment as the layout changes.
    - The default metadata panels have incorrectly positioned text. It should be centered.
- The Search field or text inputs have a default text which causes the input to reset to that text when user clears the field.


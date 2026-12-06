# Current

Now big one. There is certain geometry missing when realizing map - mainly at corners, where notches appear. I want to deal with it in level gen, telling consumers (like `editor` sibling project) how to fill such notches so corners are properly shown without notch. Examples:
- corner of room
- space where roof/floor and wall meet
- opening at corner (like window)
- opening over floor between floor and empty space (like bottom part of door to room hovering in void)
- and I am sure few other cases that do not happen in placeholder builder
Investigate, plan it.

# Notes
- We need proper handling of too long step loop in generation loop.
- We need to handle feature-entity interactions, including collisions. Do it when we actually start to use features.

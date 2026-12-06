# Current

- There is certain geometry missing when realizing map - mainly at corners, where cuts appear. I want to deal with it in level gen, telling consumers how to fill such cuts so corners are properly shown. Examples:
  - corner of room
  - space where roof/floor and wall meet
  - opening at corner (like window)
  - opening over floor between floor and empty space (like bottom part of door to room hovering in void)
Investigate, plan it.

- We need information about connected objects. For example, placeholder builder sometimes can put two windows next to each other and I want sometimes to have two windows and sometimes one wider window. We encode information about it in map data and in realization we indicate correct window piece to use (small window, left part of wide window, middle part of wide window, right part of wide window). Notes:
  - We can specify any connection, including disjointed ones. How to intepret it will depend on what kind of piece it is. Though for windows only neighbours make sense. Validator will verify allowed connections.
Investigate best way to have that information and plan it.


# Notes
- We need proper handling of too long step loop in generation loop.
- We need to handle feature-entity interactions, including collisions. Do it when we actually start to use features.

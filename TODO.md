# Current

- We need to link entities sometimes. Simplest example is wardrobe with front clearance (reserve entity). If someone deletes wardrobe, linked reserve entity also should disappear. Same if someone deletes reserve entity.
Design link to be universal, between any entities (not just between prop and reserve) for other future purposes.

- Reservation entities should have soft and hard reserved slots. Hard are always enforced and soft could be ignored under certain circumstances like high degeneration. After all, in theory you can put wardrobe in middle of room - nothing supernatural in that, but unusual. Note: builder determines when to ignore soft reserved slots, check simply gets additional canIgnoreSoftSlots param.
Plan it.

- Possible bug in progress of generation using placeholder builder: first step is at 5%, second step is at 65% (why that value, exactly?), third step is still on 65% (why? it should progress) and last step finishes. Investigate.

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

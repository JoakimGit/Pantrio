# Pantrio

The recipe and inventory context for organizing ingredients and deciding what can be cooked.

## Language

**Ingredient**:
A named food item shared by recipes and inventory. Different forms, such as fresh and canned tomato, may be distinct Ingredients.

**Recipe**:
A saved description of a dish, made up of its ingredient lines and ordered steps.

**Recipe ingredient**:
An Ingredient used in a Recipe, with its own quantity, unit, and optional note. A Recipe may use the same Ingredient in multiple lines.

**Optional recipe ingredient**:
A Recipe ingredient line that improves a Recipe but is not required to cook it. Required lines determine missing ingredients and cookability; optional lines may separately indicate whether their required quantity is present, partial, or absent.

**Pantry staple**:
An Ingredient assumed to be available in the user's pantry regardless of its recorded Inventory quantity. It is an explicit Ingredient-level property, not an inferred category or name, and it does not prevent the Ingredient from being recorded in Inventory.

**Recipe step**:
An ordered instruction in a Recipe, optionally accompanied by a photo.

**Tag**:
A user-entered label for organizing Recipes.

**Inventory item**:
A recorded quantity of an Ingredient the user has, optionally distinguished by an expiration date and, when present, its kind.

**Expiration kind**:
The type of date shown on a food package: use-by, best-before, or unknown. It records the label, not whether food is safe to eat after the date.

**Unit**:
A way to express an Ingredient quantity by mass, volume, or count.

**Ingredient category**:
A flat, reusable grouping of Ingredients, such as “green vegetable”.

**Substitution**:
A permitted replacement of one Ingredient with another Ingredient or with an Ingredient category.

**Direct substitution**:
A symmetric, global substitution relationship between two specific Ingredients.

**Category substitution**:
A one-way, global substitution relationship from one Ingredient to all members of an Ingredient category.

**Substitution override**:
A Recipe-specific addition or exclusion that changes substitutes available for that Recipe without changing global relationships or category membership.

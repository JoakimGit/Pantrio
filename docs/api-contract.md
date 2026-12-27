# MVP API and Media Contract

## Conventions and architecture

- ASP.NET Core Minimal API, EF Core, and Azure SQL.
- All API routes use `/api`. All resource endpoints require the authenticated session cookie.
- JSON uses camelCase. Resource IDs are UUID strings. Dates are `YYYY-MM-DD`; timestamps are ISO 8601 UTC strings.
- Quantities are positive decimal strings with at most six decimal places. Supported units are `g`, `kg`, `ml`, `l`, `tsp`, `tbsp`, `piece`, `slice`, `can`, and `package`.
- Normalize compatible units as decided in [issue 4](https://github.com/JoakimGit/Pantrio/issues/4). Count units are not converted to one another. Responses return quantities normalized to canonical Units (`g`, `ml`, and the count Units themselves), formatted to six decimal places.
- Collection endpoints return arrays of full resources. The API does not paginate, sort, or filter collections; the SPA handles these operations locally for resource lists, while computed endpoints such as `GET /api/recipes/cookable` define their own filtering and ordering.
- Mutations are online and server-authoritative. The MVP does not use offline writes, ETags, or `If-Match`.

## Authentication

### `POST /api/auth/login`

Request:

```json
{ "password": "string" }
```

On success, return `204 No Content` and set a server-side session cookie with `HttpOnly`, `Secure`, and `SameSite=None`. Return `400` for a missing or blank password and `401` for an invalid password.

Limit login attempts to 10 failures per IP per 15 minutes; return `429 Too Many Requests` with a `Retry-After` header and retry delay when limited.

### `GET /api/auth/session`

Return `204 No Content` when the request carries a valid session, and `401 Unauthorized` otherwise.

### `POST /api/auth/logout`

Invalidate the current session and return `204 No Content`, whether or not a valid session exists.

Store the password hash as an Azure Container Apps secret. Require HTTPS and allow credentialed CORS only from configured frontend origins. The SPA redirects authenticated API requests that receive `401` to its login page.

In Development, the API also publishes an OpenAPI document at `/openapi/v1.json` and a Scalar API reference UI at `/scalar/v1`.

## Ingredients

### Ingredient resource

```json
{
  "id": "uuid",
  "name": "Tomato",
  "archived": false
}
```

### Operations

- `GET /api/ingredients` — list all Ingredients; archived items may be included for management.
- `GET /api/ingredients/{id}` — retrieve one Ingredient.
- `POST /api/ingredients` — create an Ingredient.
- `PATCH /api/ingredients/{id}` — rename an Ingredient.
- `POST /api/ingredients/{id}/archive` — hide it from new Recipe and Inventory selection while retaining references.
- `POST /api/ingredients/{id}/restore` — make an archived Ingredient available for new references.
- `POST /api/ingredients/{id}/merge` — merge into the requested `targetId`, preserving separate Recipe ingredient lines and quantities, then remove the source Ingredient.

Names are trimmed and compared using case-insensitive exact matching. A name must identify at most one Ingredient. Ingredient creation is explicit: forms create the Ingredient first and then submit its ID with a Recipe or Inventory mutation.

Create request:

```json
{ "name": "Tomato" }
```

## Tags

### Tag resource

```json
{ "id": "uuid", "name": "Dinner" }
```

### Operations

- `GET /api/tags`
- `GET /api/tags/{id}`
- `POST /api/tags`
- `PATCH /api/tags/{id}`
- `DELETE /api/tags/{id}`

Tag names are trimmed and compared case-insensitively. A create or rename collision returns `409` with the existing Tag ID. Renaming updates the name shown on all Recipes. Deleting a Tag removes its association from all Recipes. Recipe forms may create a Tag explicitly through `POST /api/tags`; after success, the UI selects the returned Tag automatically and keeps the dropdown available for further selections.

Recipe responses include full Tags as `{ "id": "uuid", "name": "Dinner" }` objects. Recipe writes refer to Tags using `tagIds`.

Create/update request:

```json
{ "name": "Dinner" }
```

## Recipes

### Recipe resource

Recipe responses, including items in `GET /api/recipes`, contain the full resource:

```json
{
  "id": "uuid",
  "title": "Tomato soup",
  "rating": 5,
  "prepTimeMinutes": 15,
  "cookTimeMinutes": 30,
  "servings": 4,
  "notes": "Blend before serving.",
  "tags": [{ "id": "uuid", "name": "Dinner" }],
  "coverPhotoId": "uuid",
  "coverPhotoUrl": "/api/recipes/uuid/cover",
  "ingredients": [
    {
      "id": "uuid",
      "position": 1,
      "ingredientId": "uuid",
      "ingredientName": "Tomato",
      "quantity": "500.000000",
      "unit": "g",
      "note": "Diced"
    }
  ],
  "steps": [
    {
      "id": "uuid",
      "position": 1,
      "instruction": "Add the tomatoes.",
      "photoId": "uuid",
      "photoUrl": "/api/recipes/uuid/steps/uuid/photo"
    }
  ],
  "createdAt": "2026-01-01T12:00:00Z",
  "updatedAt": "2026-01-01T12:00:00Z"
}
```

Optional values are omitted when absent. A Recipe requires a trimmed title, at least one ingredient line, and at least one ordered step with nonblank instruction text. Ingredient lines may repeat an Ingredient. Rating, if present, is a whole number from 1 through 5. Prep time, cook time, and servings, if present, are positive integers. Recipe source and categories are not part of the MVP.

### Operations

- `GET /api/recipes` — list full Recipes.
- `GET /api/recipes/{id}` — retrieve one full Recipe.
- `POST /api/recipes` — create a Recipe.
- `PUT /api/recipes/{id}` — replace Recipe data and media state.
- `DELETE /api/recipes/{id}` — delete the Recipe and its owned photos.

Recipe create/update data includes `title`, optional `rating`, `prepTimeMinutes`, `cookTimeMinutes`, `servings`, and `notes`, `tagIds`, `ingredients`, and ordered `steps`. Ingredient writes use `ingredientId`, positive decimal-string `quantity`, `unit`, and optional line `note`. Ingredient lines include their 1-based `position` in responses; positions may skip numbers to preserve empty grouping lines. A write may include `{ "sectionBreak": true }` entries in `ingredients` to represent an empty line separating ingredient groups. Section breaks are not stored as ingredient lines and do not appear in responses. Each step has required `instruction`; step IDs are stable across updates.

Example `recipe` part:

```json
{
  "title": "Tomato soup",
  "rating": 5,
  "tagIds": ["uuid"],
  "ingredients": [
    { "ingredientId": "uuid", "quantity": "500", "unit": "g", "note": "Diced" },
    { "sectionBreak": true },
    { "ingredientId": "uuid", "quantity": "2", "unit": "l" }
  ],
  "steps": [
    { "id": "uuid", "instruction": "Add the tomatoes.", "photoId": "uuid" },
    { "instruction": "Simmer until soft." }
  ]
}
```

On create, omit server-assigned IDs and photo IDs. On update, include IDs for existing steps. A new step has no `id`; the server assigns one. Existing photo IDs indicate which media to retain. A `null` photo ID removes that media. Omit optional scalar fields to leave them unset.

Recipe forms create Ingredients and Tags through their respective endpoints, then submit their returned IDs when saving the Recipe.

### Create and update with media

`POST /api/recipes` uses `multipart/form-data`. `PUT /api/recipes/{id}` accepts JSON when no new files are uploaded, or `multipart/form-data` when replacing or adding photos. For multipart requests, the `recipe` part contains the JSON Recipe data. Optional file parts are `coverPhoto` and `stepPhoto_{position}`, where the position is the step's zero-based index in the submitted ordered steps.

For an update, the `recipe` part contains the replacement Recipe fields. Multipart file parts named `stepPhoto_{position}` attach to the step at that zero-based position in the submitted ordered steps; the step's stable ID in the JSON identifies which existing step is being retained or changed.

- Send the existing cover photo ID to keep it, `null` (or omit it) to remove it, or a `coverPhoto` file to replace it.
- Each existing step keeps its stable ID. Send its existing photo ID to keep that photo, `null` (or omit it) to remove it, or a `stepPhoto_{position}` file to replace it.
- New steps have no photo unless a file is uploaded for them.
- Removing a step removes its associated photo.

For creation, step photos are associated by their zero-based position in the submitted steps. The server assigns resource and step IDs and returns the full Recipe, including stable step IDs, photo IDs, and protected photo URLs.

Validate all fields and image files before writing. Persist Recipe data and photo bytes in Azure SQL as one atomic operation. `POST` returns `201 Created` with a `Location` header; `PUT` returns the updated full Recipe.

## Inventory

### Inventory resource

```json
{
  "id": "uuid",
  "ingredientId": "uuid",
  "ingredientName": "Tomato",
  "quantity": "1000.000000",
  "unit": "g",
  "expirationDate": "2026-01-20",
  "expirationKind": "useBy"
}
```

`expirationKind` is `useBy`, `bestBefore`, or `unknown`, and is omitted when there is no expiration date. Past dates are accepted; items are not automatically deleted or archived.

### Operations

- `GET /api/inventory` — list all full Inventory items.
- `GET /api/inventory/{id}` — retrieve one item.
- `POST /api/inventory` — add an item.
- `PUT /api/inventory/{id}` — replace an item's Ingredient, quantity, unit, and expiration data.
- `DELETE /api/inventory/{id}` — remove an item.

An item requires an active `ingredientId`, positive decimal-string `quantity`, and supported `unit`. `expirationKind` requires `expirationDate`; without a date, no kind is stored.

Create/update request:

```json
{
  "ingredientId": "uuid",
  "quantity": "1000",
  "unit": "g",
  "expirationDate": "2026-01-20",
  "expirationKind": "useBy"
}
```

When adding or updating an item, merge quantities only when Ingredient, exact expiration date, and expiration kind all match, and the units are compatible. If there is no expiration date, both items must also have no expiration kind. Items with different expiration kinds remain separate. On update, if the edited item matches another existing item, merge into that existing item and return it; the edited row is removed. A create that produces a new row returns `201 Created`; a create merged into an existing row returns `200 OK`.

## What can I cook

### `GET /api/recipes/cookable`

Returns every Recipe with at most 4 missing unique Ingredients, evaluated independently against the full current Inventory. Evaluation is read-only: it never consumes Inventory, considers meal sequences, or mutates data.

#### Matching semantics

- Matching uses canonical Ingredient identity: Recipe ingredient lines and Inventory items reference Ingredient IDs, so aliases and merged Ingredients resolve to the same Ingredient automatically. Substitutions and pantry staples are out of scope.
- For each Recipe and Ingredient, aggregate Recipe ingredient quantities per Unit dimension across all ingredient lines, and aggregate Inventory item quantities per Unit dimension across all Inventory items for that Ingredient. Convert compatible Units using the fixed conversions (`kg`→`g`, `l`/`ml`/`tsp`/`tbsp`→`ml`). Each count Unit (`piece`, `slice`, `can`, `package`) is its own dimension and is never converted to another count Unit.
- Expiration date and Expiration kind are ignored: past-dated Inventory items still count.
- An Ingredient is missing when any dimension required by the Recipe has Inventory below the aggregated requirement. Each deficient dimension reports the shortfall as `requirement - availability`, expressed as a canonical decimal-string quantity and canonical Unit (`g`, `ml`, or the count Unit itself). When Inventory has no quantity in a required dimension, the shortfall is the full requirement.
- The missing unique Ingredient count is the number of distinct Ingredients with at least one positive shortfall across dimensions. A Recipe with zero missing Ingredients has `canCookNow: true` and an empty `missingIngredients` array. Recipes with more than 4 missing unique Ingredients are omitted from the response.
- Entries are ordered by missing unique Ingredient count ascending, then Recipe title ascending case-insensitively, then Recipe ID ascending.
- Missing Ingredients are ordered case-insensitively by `ingredientName`, then `ingredientId` ascending. Shortfalls are ordered deterministically by canonical Unit ascending.

#### Response

```json
[
  {
    "recipe": {
      "id": "uuid",
      "title": "Tomato soup",
      "rating": 5,
      "prepTimeMinutes": 15,
      "cookTimeMinutes": 30,
      "servings": 4,
      "notes": "Blend before serving.",
      "tags": [{ "id": "uuid", "name": "Dinner" }],
      "coverPhotoId": "uuid",
      "coverPhotoUrl": "/api/recipes/uuid/cover",
      "ingredients": [
        {
          "id": "uuid",
          "position": 1,
          "ingredientId": "uuid",
          "ingredientName": "Tomato",
          "quantity": "500.000000",
          "unit": "g",
          "note": "Diced"
        }
      ],
      "steps": [
        {
          "id": "uuid",
          "position": 1,
          "instruction": "Add the tomatoes.",
          "photoId": "uuid",
          "photoUrl": "/api/recipes/uuid/steps/uuid/photo"
        }
      ],
      "createdAt": "2026-01-01T12:00:00Z",
      "updatedAt": "2026-01-01T12:00:00Z"
    },
    "canCookNow": false,
    "missingIngredients": [
      {
        "ingredientId": "uuid",
        "ingredientName": "Tomato",
        "shortfalls": [{ "quantity": "250.000000", "unit": "g" }]
      }
    ]
  }
]
```

Each entry contains the full Recipe resource as `recipe`, a `canCookNow` boolean, and `missingIngredients` with each missing Ingredient's `ingredientId`, `ingredientName`, and `shortfalls` (`quantity` and canonical `unit`). Partial matches remain included with every missing Ingredient and shortfall listed.

## Media handling

Store photos as compressed binary data in Azure SQL, with media IDs, content type, size, and dimensions in metadata. Do not store originals or expose public storage URLs. API photo URLs require the authenticated session and stream the image to the client.

- Accept JPEG, PNG, and WebP uploads.
- Reject an original file larger than 10 MB with `413 Payload Too Large`.
- Reject unsupported media with `415 Unsupported Media Type`.
- Normalize accepted images to WebP with a maximum dimension of 1600 pixels, preserving aspect ratio.
- Strip EXIF and other embedded metadata, including GPS coordinates.

The API owns upload, retrieval, replacement, and deletion. Direct browser-to-storage uploads are out of scope.

Media `413` and `415` Problem Details responses include a `field` extension naming the offending file part (`coverPhoto` or `stepPhoto_{position}`) so forms can attach the error to the matching photo field. Validation problems refer to photo fields as `coverPhoto`, `coverPhotoId`, `stepPhoto_{position}`, and `steps[{index}].photoId`; files uploaded for positions that do not match a submitted step are reported under `steps`, and malformed or unknown file part names are reported under their part name.

## Validation and errors

Use ASP.NET Core Problem Details responses with `application/problem+json`. Include field-level validation details where applicable. Do not expose stack traces, SQL details, or other implementation internals.

- `400 Bad Request` — malformed input, validation failure, or domain rule failure.
- `401 Unauthorized` — missing or invalid session.
- `404 Not Found` — requested resource does not exist; identify the resource type and opaque ID when possible.
- `409 Conflict` — normalized Tag name collision; include the existing resource ID.
- `413 Payload Too Large` — media exceeds the upload limit.
- `415 Unsupported Media Type` — uploaded file type is unsupported.
- `429 Too Many Requests` — login rate limit reached.
- `500 Internal Server Error` — unexpected failure.

Do not use `422` for the MVP; domain failures use `400`.

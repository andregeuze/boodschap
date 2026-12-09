# Recipes

## Scope

Recipes owns a simple temporary draft on web (`/recipes`) and Android: an editable title, an optional JPG/PNG/WebP photo (up to 5 MB), and ingredients that can be added, checked, and removed. The draft is held in memory only and is reset when leaving and reopening the screen; it is not saved or shared between devices.

The existing authenticated `POST /api/recipes/search` endpoint and n8n integration remain available for API clients, but the draft screens no longer call them.

## Architectural Boundary

The feature is one Razor project containing its Domain, Application, Infrastructure, and Presentation layers. The draft no longer loads the Nutrition catalog. Feature dependencies must not reference Nutrition infrastructure or presentation.

The Web host composes the feature through `RecipesModule`, registers its assembly for Razor route discovery, and controls navigation and route availability through `RecipeFeatureOptions`.

## Test Strategy

Feature behavior lives in `tests/Boodschap.Features.Recipes.Tests/`. App-shell navigation behavior belongs in `tests/Boodschap.Tests/`.
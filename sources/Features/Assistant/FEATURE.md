# Assistant feature

The Assistant feature lets signed-in users ask the Boodschap Foundry prompt agent general questions about food products, nutrition, recipes, and cooking in the Netherlands.

## Boundaries

- Web UI: `/assistant`, linked from the app navigation and the shopping overview.
- Mobile UI: an in-app chat screen opened from the shopping overview or the AI tab in the four-item bottom navigation.
- Mobile API: `POST /api/assistant/chat`, protected by the Mobile Bearer authentication scheme.
- The web host calls the Foundry project directly. The Android app calls the same host API; neither client receives an Azure token.
- Conversation messages are held only in client memory and are not persisted by Boodschap. Requests are limited to 20 alternating messages, 2,000 characters per message, and 12,000 characters total.

## Foundry configuration

The host reads `Foundry:ProjectEndpoint`, `Foundry:AgentName`, `Foundry:ModelDeploymentName`, and optional `Foundry:TimeoutSeconds` from configuration. Defaults for the existing project and agent are in the web host's `appsettings.json`; override them with environment variables or deployment configuration as needed.

The host obtains a data-plane access token using `DefaultAzureCredential` for `https://ai.azure.com/.default`. Developers can use their Azure CLI sign-in locally. In Azure, grant the web host's managed identity the required Foundry project data-plane role. Do not configure Foundry credentials in the Android app.

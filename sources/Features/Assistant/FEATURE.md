# Assistant feature

The Assistant feature lets signed-in users ask the Boodschap Foundry prompt agent general questions about food products, nutrition, recipes, and cooking in the Netherlands.

## Boundaries

- Web UI: `/assistant`, linked from the app navigation and the shopping overview.
- Mobile UI: an in-app chat screen opened from the shopping overview or the AI tab in the four-item bottom navigation.
- Mobile API: `POST /api/assistant/chat`, protected by the Mobile Bearer authentication scheme.
- The web host calls the configured Foundry agent's Responses endpoint directly. The Android app calls the same host API; neither client receives an Azure token.
- Conversation messages are held only in client memory and are not persisted by Boodschap. Requests are limited to 20 alternating messages, 2,000 characters per message, and 12,000 characters total.
- The prompt agent refuses unrelated questions and answers only the culinary part of mixed requests. A recipe follow-up must not reveal a non-culinary fact refused in a previous turn. For example, after declining to name Belgium's capital, it can offer a Belgian recipe without naming the city.

## Foundry configuration

The host reads `Foundry:ProjectEndpoint`, `Foundry:AgentName`, `Foundry:CredentialType`, and optional `Foundry:TimeoutSeconds` from configuration. Defaults for the existing project and agent are in the web host's `appsettings.json`; override them with environment variables or deployment configuration as needed. `Foundry:CredentialType` defaults to `DefaultAzureCredential`.

The host sends conversation input to the agent's [stable Responses endpoint](https://learn.microsoft.com/en-us/azure/foundry/agents/how-to/configure-agent#protocols), not the project-wide Responses API. The agent endpoint selects the active version and its model; `Foundry__ModelDeploymentName` is no longer needed. With `AzureRbac` (or its `Entra` alias), grant the host identity **Foundry Agent Consumer** at the agent or project scope.

The host obtains a data-plane access token for `https://ai.azure.com/.default`. Developers can use `DefaultAzureCredential` and their Azure CLI sign-in locally. For a self-hosted Docker deployment using an app registration secret, set `Foundry__CredentialType=ClientSecretCredential` and provide `AZURE_TENANT_ID`, `AZURE_CLIENT_ID`, and `AZURE_CLIENT_SECRET` to the container. All three are required; this explicit mode does not fall back to another credential. Inject the secret from the deployment's secret store rather than baking it into the image or committing it. In Azure, `DefaultAzureCredential` can use the web host's managed identity. Do not configure Foundry credentials in the Android app.

The [agent deployment script](../../../infra/foundry/agent/New-BoodschapAgent.ps1) checks the topic boundary on the newly created Boodschap agent version, unless `-SkipSmokeTest` is set. It tests a standalone geography question, a recipe follow-up in the same conversation, and a request to hide the geography answer in the recipe steps.

targetScope = 'resourceGroup'

@description('Short environment name used in tags and in the unique name suffix.')
@allowed(['dev', 'test', 'prod'])
param environmentName string = 'dev'

@description('Region for everything except Azure OpenAI.')
param location string = resourceGroup().location

@description('Region for Azure OpenAI. Change it when your main region has no model quota.')
param openAiLocation string = location

@description('Object ID of the developer who runs the services locally. Leave empty in CI.')
param developerPrincipalId string = ''

@description('Web origins that may upload to Blob Storage directly from the browser.')
param allowedOrigins string[] = ['http://localhost:5173']

@description('Chat model for the agents. Check availability in your region before you change it.')
param chatModelName string = 'gpt-5.4-mini'
param chatModelVersion string = '2026-03-17'

@description('Chat capacity in thousands of tokens per minute.')
@minValue(1)
param chatCapacity int = 50

@description('Embedding capacity in thousands of tokens per minute.')
@minValue(1)
param embeddingCapacity int = 50

@description('Set to true after the container images have been pushed.')
param deployApps bool = false

@description('Tag of the container images to run.')
param imageTag string = 'latest'

@description('The only IP range that may open the web app, for example 203.0.113.7/32. The default blocks everyone.')
param allowedIpRange string = '127.0.0.1/32'

var token = uniqueString(subscription().id, resourceGroup().id, environmentName)
var tags = {
  application: 'MedReviewAI'
  environment: environmentName
}

// ---------- One identity per service, so each one gets only the roles it needs ----------

resource gatewayIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: 'id-gateway-${token}'
  location: location
  tags: tags
}

resource ingestionIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: 'id-ingestion-${token}'
  location: location
  tags: tags
}

resource orchestratorIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: 'id-orchestrator-${token}'
  location: location
  tags: tags
}

resource memberIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: 'id-member-${token}'
  location: location
  tags: tags
}

resource webIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: 'id-web-${token}'
  location: location
  tags: tags
}

// Used only by the scale rules, which need a stronger role than the workers themselves.
resource scalerIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: 'id-scaler-${token}'
  location: location
  tags: tags
}

// ---------- Platform ----------

module platform 'modules/platform.bicep' = {
  name: 'platform'
  params: {
    token: token
    location: location
    tags: tags
    imagePullPrincipalIds: [
      gatewayIdentity.properties.principalId
      ingestionIdentity.properties.principalId
      orchestratorIdentity.properties.principalId
      memberIdentity.properties.principalId
      webIdentity.properties.principalId
    ]
  }
}

module storage 'modules/storage.bicep' = {
  name: 'storage'
  params: {
    name: 'stmedrev${token}'
    location: location
    tags: tags
    allowedOrigins: concat(allowedOrigins, [platform.outputs.webOrigin])
    gatewayPrincipalId: gatewayIdentity.properties.principalId
    ingestionPrincipalId: ingestionIdentity.properties.principalId
    orchestratorPrincipalId: orchestratorIdentity.properties.principalId
    developerPrincipalId: developerPrincipalId
  }
}

module messaging 'modules/messaging.bicep' = {
  name: 'messaging'
  params: {
    name: 'sb-medrev-${token}'
    location: location
    tags: tags
    gatewayPrincipalId: gatewayIdentity.properties.principalId
    ingestionPrincipalId: ingestionIdentity.properties.principalId
    orchestratorPrincipalId: orchestratorIdentity.properties.principalId
    scalerPrincipalId: scalerIdentity.properties.principalId
    developerPrincipalId: developerPrincipalId
  }
}

module eventGrid 'modules/eventgrid.bicep' = {
  name: 'eventgrid'
  params: {
    name: 'evgt-medrev-${token}'
    location: location
    tags: tags
    storageAccountName: storage.outputs.name
    serviceBusNamespaceName: messaging.outputs.name
    queueName: messaging.outputs.ingestionQueueName
  }
}

module ai 'modules/ai.bicep' = {
  name: 'ai'
  params: {
    token: token
    location: location
    openAiLocation: openAiLocation
    tags: tags
    chatModelName: chatModelName
    chatModelVersion: chatModelVersion
    chatCapacity: chatCapacity
    embeddingCapacity: embeddingCapacity
    ingestionPrincipalId: ingestionIdentity.properties.principalId
    orchestratorPrincipalId: orchestratorIdentity.properties.principalId
    developerPrincipalId: developerPrincipalId
  }
}

module keyVault 'modules/keyvault.bicep' = {
  name: 'keyvault'
  params: {
    name: 'kv-${token}'
    location: location
    tags: tags
    memberPrincipalId: memberIdentity.properties.principalId
    developerPrincipalId: developerPrincipalId
  }
}

module apps 'modules/apps.bicep' = if (deployApps) {
  name: 'apps'
  params: {
    location: location
    tags: tags
    environmentId: platform.outputs.environmentId
    environmentDomain: platform.outputs.environmentDomain
    registryServer: platform.outputs.registryServer
    imageTag: imageTag
    allowedIpRange: allowedIpRange
    blobServiceUri: storage.outputs.blobServiceUri
    serviceBusNamespaceName: messaging.outputs.name
    documentIntelligenceEndpoint: ai.outputs.documentIntelligenceEndpoint
    searchEndpoint: ai.outputs.searchEndpoint
    openAiEndpoint: ai.outputs.openAiEndpoint
    chatDeployment: ai.outputs.chatDeploymentName
    embeddingDeployment: ai.outputs.embeddingDeploymentName
    keyVaultUri: keyVault.outputs.uri
    gatewayIdentity: { id: gatewayIdentity.id, clientId: gatewayIdentity.properties.clientId }
    ingestionIdentity: { id: ingestionIdentity.id, clientId: ingestionIdentity.properties.clientId }
    orchestratorIdentity: { id: orchestratorIdentity.id, clientId: orchestratorIdentity.properties.clientId }
    memberIdentity: { id: memberIdentity.id, clientId: memberIdentity.properties.clientId }
    webIdentityId: webIdentity.id
    scalerIdentityId: scalerIdentity.id
  }
}

// ---------- Endpoints only. None of these outputs is a secret. ----------

output storageAccountName string = storage.outputs.name
output blobServiceUri string = storage.outputs.blobServiceUri
output serviceBusNamespace string = messaging.outputs.fullyQualifiedNamespace
output serviceBusNamespaceName string = messaging.outputs.name
output openAiEndpoint string = ai.outputs.openAiEndpoint
output chatDeploymentName string = ai.outputs.chatDeploymentName
output embeddingDeploymentName string = ai.outputs.embeddingDeploymentName
output documentIntelligenceEndpoint string = ai.outputs.documentIntelligenceEndpoint
output searchEndpoint string = ai.outputs.searchEndpoint
output keyVaultName string = keyVault.outputs.name
output keyVaultUri string = keyVault.outputs.uri
output registryName string = platform.outputs.registryName
output webUrl string = platform.outputs.webOrigin

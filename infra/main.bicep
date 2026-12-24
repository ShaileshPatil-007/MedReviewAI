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

// ---------- Platform ----------

module storage 'modules/storage.bicep' = {
  name: 'storage'
  params: {
    name: 'stmedrev${token}'
    location: location
    tags: tags
    allowedOrigins: allowedOrigins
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

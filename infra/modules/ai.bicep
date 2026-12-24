param token string
param location string
param openAiLocation string
param tags object
param chatModelName string
param chatModelVersion string
param chatCapacity int
param embeddingCapacity int
param ingestionPrincipalId string
param orchestratorPrincipalId string
param developerPrincipalId string

var roles = {
  openAiUser: '5e0bd9bd-7b93-4f28-af87-19fc36ad61bd'
  cognitiveServicesUser: 'a97b65f3-24c7-4388-baec-2e87135dc908'
  searchServiceContributor: '7ca78c08-252a-4471-8644-bb5ff32d4ba0'
  searchIndexDataContributor: '8ebe5a00-799e-43f5-93ac-243d3dce84a7'
  searchIndexDataReader: '1407120a-92aa-4202-b7e9-c0e197c71c8f'
}

var openAiUsers = [ingestionPrincipalId, orchestratorPrincipalId]

// Ingestion creates the index and writes documents. The orchestrator can only query.
var searchAssignments = [
  { principalId: ingestionPrincipalId, roleId: roles.searchServiceContributor }
  { principalId: ingestionPrincipalId, roleId: roles.searchIndexDataContributor }
  { principalId: orchestratorPrincipalId, roleId: roles.searchIndexDataReader }
]

var developerSearchRoleIds = [roles.searchServiceContributor, roles.searchIndexDataContributor]

resource openAi 'Microsoft.CognitiveServices/accounts@2025-06-01' = {
  name: 'oai-medrev-${token}'
  location: openAiLocation
  tags: tags
  kind: 'OpenAI'
  sku: { name: 'S0' }
  properties: {
    customSubDomainName: 'oai-medrev-${token}' // Entra sign-in needs a custom subdomain.
    disableLocalAuth: true // No API keys.
    publicNetworkAccess: 'Enabled'
  }
}

resource embeddingDeployment 'Microsoft.CognitiveServices/accounts/deployments@2025-06-01' = {
  parent: openAi
  name: 'embedding'
  sku: { name: 'GlobalStandard', capacity: embeddingCapacity }
  properties: {
    model: { format: 'OpenAI', name: 'text-embedding-3-large', version: '1' }
  }
}

// An Azure OpenAI account accepts one deployment change at a time, hence dependsOn.
resource chatDeployment 'Microsoft.CognitiveServices/accounts/deployments@2025-06-01' = {
  parent: openAi
  name: 'chat'
  dependsOn: [embeddingDeployment]
  sku: { name: 'GlobalStandard', capacity: chatCapacity }
  properties: {
    model: { format: 'OpenAI', name: chatModelName, version: chatModelVersion }
    versionUpgradeOption: 'OnceCurrentVersionExpired'
  }
}

resource documentIntelligence 'Microsoft.CognitiveServices/accounts@2025-06-01' = {
  name: 'di-medrev-${token}'
  location: location
  tags: tags
  kind: 'FormRecognizer' // The resource type kept its old name.
  sku: { name: 'S0' } // The free F0 tier reads only the first two pages.
  properties: {
    customSubDomainName: 'di-medrev-${token}'
    disableLocalAuth: true
    publicNetworkAccess: 'Enabled'
  }
}

resource search 'Microsoft.Search/searchServices@2025-05-01' = {
  name: 'srch-medrev-${token}'
  location: location
  tags: tags
  sku: { name: 'basic' }
  properties: {
    replicaCount: 1
    partitionCount: 1
    disableLocalAuth: true
    semanticSearch: 'free'
  }
}

resource servicesUseOpenAi 'Microsoft.Authorization/roleAssignments@2022-04-01' = [
  for principalId in openAiUsers: {
    scope: openAi
    name: guid(openAi.id, principalId, roles.openAiUser)
    properties: {
      principalId: principalId
      principalType: 'ServicePrincipal'
      roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roles.openAiUser)
    }
  }
]

resource ingestionReadsDocuments 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: documentIntelligence
  name: guid(documentIntelligence.id, ingestionPrincipalId, roles.cognitiveServicesUser)
  properties: {
    principalId: ingestionPrincipalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roles.cognitiveServicesUser)
  }
}

resource servicesUseSearch 'Microsoft.Authorization/roleAssignments@2022-04-01' = [
  for a in searchAssignments: {
    scope: search
    name: guid(search.id, a.principalId, a.roleId)
    properties: {
      principalId: a.principalId
      principalType: 'ServicePrincipal'
      roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', a.roleId)
    }
  }
]

resource developerUsesOpenAi 'Microsoft.Authorization/roleAssignments@2022-04-01' = if (!empty(developerPrincipalId)) {
  scope: openAi
  name: guid(openAi.id, developerPrincipalId, roles.openAiUser)
  properties: {
    principalId: developerPrincipalId
    principalType: 'User'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roles.openAiUser)
  }
}

resource developerReadsDocuments 'Microsoft.Authorization/roleAssignments@2022-04-01' = if (!empty(developerPrincipalId)) {
  scope: documentIntelligence
  name: guid(documentIntelligence.id, developerPrincipalId, roles.cognitiveServicesUser)
  properties: {
    principalId: developerPrincipalId
    principalType: 'User'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roles.cognitiveServicesUser)
  }
}

resource developerUsesSearch 'Microsoft.Authorization/roleAssignments@2022-04-01' = [
  for roleId in developerSearchRoleIds: if (!empty(developerPrincipalId)) {
    scope: search
    name: guid(search.id, developerPrincipalId, roleId)
    properties: {
      principalId: developerPrincipalId
      principalType: 'User'
      roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roleId)
    }
  }
]

output openAiEndpoint string = 'https://${openAi.name}.openai.azure.com/'
output chatDeploymentName string = chatDeployment.name
output embeddingDeploymentName string = embeddingDeployment.name
output documentIntelligenceEndpoint string = documentIntelligence.properties.endpoint
output searchEndpoint string = 'https://${search.name}.search.windows.net'

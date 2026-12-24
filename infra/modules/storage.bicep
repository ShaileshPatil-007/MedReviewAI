param name string
param location string
param tags object
param allowedOrigins string[]
param gatewayPrincipalId string
param ingestionPrincipalId string
param orchestratorPrincipalId string
param developerPrincipalId string

var roles = {
  blobDataContributor: 'ba92f5b4-2d11-453d-a403-e96b0029c9fe'
  blobDataReader: '2a2b9908-6ea1-4ae2-8e65-a410df84e7d1'
  blobDelegator: 'db58b8e5-c6ad-4a2a-8342-4190687cbf4a'
}

var developerRoleIds = [roles.blobDelegator, roles.blobDataContributor]

var rawDocumentsAssignments = [
  { principalId: gatewayPrincipalId, roleId: roles.blobDataContributor }
  { principalId: ingestionPrincipalId, roleId: roles.blobDataReader }
]

var processedReviewsAssignments = [
  { principalId: gatewayPrincipalId, roleId: roles.blobDataContributor } // Saves the reviewer's decision.
  { principalId: ingestionPrincipalId, roleId: roles.blobDataContributor }
  { principalId: orchestratorPrincipalId, roleId: roles.blobDataContributor }
]

resource account 'Microsoft.Storage/storageAccounts@2023-05-01' = {
  name: name
  location: location
  tags: tags
  kind: 'StorageV2'
  sku: { name: 'Standard_LRS' }
  properties: {
    allowSharedKeyAccess: false // No account keys, so a service SAS cannot be created either.
    allowBlobPublicAccess: false
    defaultToOAuthAuthentication: true
    minimumTlsVersion: 'TLS1_2'
    supportsHttpsTrafficOnly: true
    accessTier: 'Hot'
  }
}

resource blobService 'Microsoft.Storage/storageAccounts/blobServices@2023-05-01' = {
  parent: account
  name: 'default'
  properties: {
    deleteRetentionPolicy: {
      enabled: true
      days: 7
    }
    cors: {
      corsRules: [
        {
          allowedOrigins: allowedOrigins
          allowedMethods: ['PUT', 'OPTIONS']
          allowedHeaders: ['content-type', 'x-ms-blob-type', 'x-ms-version']
          exposedHeaders: ['x-ms-request-id']
          maxAgeInSeconds: 3600
        }
      ]
    }
  }
}

resource rawDocuments 'Microsoft.Storage/storageAccounts/blobServices/containers@2023-05-01' = {
  parent: blobService
  name: 'raw-documents'
}

resource processedReviews 'Microsoft.Storage/storageAccounts/blobServices/containers@2023-05-01' = {
  parent: blobService
  name: 'processed-reviews'
}

// Events that Event Grid could not deliver to Service Bus land here.
resource eventGridDeadLetter 'Microsoft.Storage/storageAccounts/blobServices/containers@2023-05-01' = {
  parent: blobService
  name: 'eventgrid-deadletter'
}

// The delegation key belongs to the account, so this role cannot be scoped to a container.
resource gatewayDelegates 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: account
  name: guid(account.id, gatewayPrincipalId, roles.blobDelegator)
  properties: {
    principalId: gatewayPrincipalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roles.blobDelegator)
  }
}

resource developerRoles 'Microsoft.Authorization/roleAssignments@2022-04-01' = [
  for roleId in developerRoleIds: if (!empty(developerPrincipalId)) {
    scope: account
    name: guid(account.id, developerPrincipalId, roleId)
    properties: {
      principalId: developerPrincipalId
      principalType: 'User'
      roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roleId)
    }
  }
]

resource rawDocumentsRoles 'Microsoft.Authorization/roleAssignments@2022-04-01' = [
  for a in rawDocumentsAssignments: {
    scope: rawDocuments
    name: guid(rawDocuments.id, a.principalId, a.roleId)
    properties: {
      principalId: a.principalId
      principalType: 'ServicePrincipal'
      roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', a.roleId)
    }
  }
]

resource processedReviewsRoles 'Microsoft.Authorization/roleAssignments@2022-04-01' = [
  for a in processedReviewsAssignments: {
    scope: processedReviews
    name: guid(processedReviews.id, a.principalId, a.roleId)
    properties: {
      principalId: a.principalId
      principalType: 'ServicePrincipal'
      roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', a.roleId)
    }
  }
]

output name string = account.name
output blobServiceUri string = account.properties.primaryEndpoints.blob

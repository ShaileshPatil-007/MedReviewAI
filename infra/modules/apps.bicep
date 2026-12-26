type appIdentity = {
  id: string
  clientId: string
}

param location string
param tags object
param environmentId string
param environmentDomain string
param registryServer string
param imageTag string
param allowedIpRange string
param blobServiceUri string
param serviceBusNamespaceName string
param documentIntelligenceEndpoint string
param searchEndpoint string
param openAiEndpoint string
param chatDeployment string
param embeddingDeployment string
param keyVaultUri string
param gatewayIdentity appIdentity
param ingestionIdentity appIdentity
param orchestratorIdentity appIdentity
param memberIdentity appIdentity
param webIdentityId string
param scalerIdentityId string

var serviceBusNamespace = '${serviceBusNamespaceName}.servicebus.windows.net'
var smallContainer = { cpu: json('0.25'), memory: '0.5Gi' }
var workerContainer = { cpu: json('0.5'), memory: '1Gi' }

var healthProbe = [
  {
    type: 'Readiness'
    httpGet: { path: '/healthz', port: 8080 }
    periodSeconds: 10
  }
]

resource member 'Microsoft.App/containerApps@2025-01-01' = {
  name: 'member'
  location: location
  tags: tags
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: { '${memberIdentity.id}': {} }
  }
  properties: {
    environmentId: environmentId
    configuration: {
      registries: [{ server: registryServer, identity: memberIdentity.id }]
      ingress: { external: false, targetPort: 8080 } // Reachable only inside this environment.
    }
    template: {
      containers: [
        {
          name: 'member'
          image: '${registryServer}/member:${imageTag}'
          resources: smallContainer
          probes: healthProbe
          env: [
            { name: 'KeyVaultUri', value: keyVaultUri }
            { name: 'ManagedIdentityClientId', value: memberIdentity.clientId }
            { name: 'CoreSystem__BaseAddress', value: 'http://localhost:8080/mock-core/' }
          ]
        }
      ]
      scale: { minReplicas: 0, maxReplicas: 2 }
    }
  }
}

resource gateway 'Microsoft.App/containerApps@2025-01-01' = {
  name: 'gateway'
  location: location
  tags: tags
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: { '${gatewayIdentity.id}': {} }
  }
  properties: {
    environmentId: environmentId
    configuration: {
      registries: [{ server: registryServer, identity: gatewayIdentity.id }]
      ingress: { external: false, targetPort: 8080 }
    }
    template: {
      containers: [
        {
          name: 'gateway'
          image: '${registryServer}/gateway:${imageTag}'
          resources: smallContainer
          probes: healthProbe
          env: [
            { name: 'Azure__BlobServiceUri', value: blobServiceUri }
            { name: 'Azure__ServiceBusNamespace', value: serviceBusNamespace }
            { name: 'Azure__ManagedIdentityClientId', value: gatewayIdentity.clientId }
          ]
        }
      ]
      // Exactly one. Chapter 3 explains why a second instance would lose events.
      scale: { minReplicas: 1, maxReplicas: 1 }
    }
  }
}

resource web 'Microsoft.App/containerApps@2025-01-01' = {
  name: 'web'
  location: location
  tags: tags
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: { '${webIdentityId}': {} }
  }
  properties: {
    environmentId: environmentId
    configuration: {
      registries: [{ server: registryServer, identity: webIdentityId }]
      ingress: {
        external: true
        targetPort: 8080
        // There is no user sign-in yet, so only your own address may connect.
        ipSecurityRestrictions: [
          { name: 'allowed-range', action: 'Allow', ipAddressRange: allowedIpRange }
        ]
      }
    }
    template: {
      containers: [
        {
          name: 'web'
          image: '${registryServer}/web:${imageTag}'
          resources: smallContainer
          env: [{ name: 'GATEWAY_HOST', value: 'gateway.internal.${environmentDomain}' }]
        }
      ]
      scale: { minReplicas: 0, maxReplicas: 2 }
    }
  }
}

resource ingestion 'Microsoft.App/containerApps@2025-01-01' = {
  name: 'ingestion'
  location: location
  tags: tags
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${ingestionIdentity.id}': {}
      '${scalerIdentityId}': {}
    }
  }
  properties: {
    environmentId: environmentId
    configuration: {
      registries: [{ server: registryServer, identity: ingestionIdentity.id }]
    }
    template: {
      containers: [
        {
          name: 'ingestion'
          image: '${registryServer}/ingestion:${imageTag}'
          resources: workerContainer
          env: [
            { name: 'Azure__BlobServiceUri', value: blobServiceUri }
            { name: 'Azure__ServiceBusNamespace', value: serviceBusNamespace }
            { name: 'Azure__DocumentIntelligenceEndpoint', value: documentIntelligenceEndpoint }
            { name: 'Azure__SearchEndpoint', value: searchEndpoint }
            { name: 'Azure__OpenAiEndpoint', value: openAiEndpoint }
            { name: 'Azure__EmbeddingDeployment', value: embeddingDeployment }
            { name: 'Azure__ManagedIdentityClientId', value: ingestionIdentity.clientId }
          ]
        }
      ]
      scale: {
        minReplicas: 0 // No documents, no cost.
        maxReplicas: 5
        rules: [
          {
            name: 'queue-length'
            custom: {
              type: 'azure-servicebus'
              identity: scalerIdentityId
              metadata: {
                namespace: serviceBusNamespaceName
                queueName: 'doc-ingestion-queue'
                messageCount: '2'
              }
            }
          }
        ]
      }
    }
  }
}

resource orchestrator 'Microsoft.App/containerApps@2025-01-01' = {
  name: 'orchestrator'
  location: location
  tags: tags
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${orchestratorIdentity.id}': {}
      '${scalerIdentityId}': {}
    }
  }
  properties: {
    environmentId: environmentId
    configuration: {
      registries: [{ server: registryServer, identity: orchestratorIdentity.id }]
    }
    template: {
      containers: [
        {
          name: 'orchestrator'
          image: '${registryServer}/orchestrator:${imageTag}'
          resources: workerContainer
          env: [
            { name: 'Azure__BlobServiceUri', value: blobServiceUri }
            { name: 'Azure__ServiceBusNamespace', value: serviceBusNamespace }
            { name: 'Azure__SearchEndpoint', value: searchEndpoint }
            { name: 'Azure__OpenAiEndpoint', value: openAiEndpoint }
            { name: 'Azure__ChatDeployment', value: chatDeployment }
            { name: 'Azure__EmbeddingDeployment', value: embeddingDeployment }
            { name: 'Azure__MemberServerUrl', value: 'https://${member.properties.configuration.ingress.fqdn}/mcp' }
            { name: 'Azure__ManagedIdentityClientId', value: orchestratorIdentity.clientId }
          ]
        }
      ]
      scale: {
        minReplicas: 0
        maxReplicas: 3 // Also a cost limit: at most three instances call the model at once.
        rules: [
          {
            name: 'subscription-length'
            custom: {
              type: 'azure-servicebus'
              identity: scalerIdentityId
              metadata: {
                namespace: serviceBusNamespaceName
                topicName: 'review-workflow-topic'
                subscriptionName: 'orchestrator-sub'
                messageCount: '2'
              }
            }
          }
        ]
      }
    }
  }
}

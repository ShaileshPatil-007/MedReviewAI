param name string
param location string
param tags object
param gatewayPrincipalId string
param ingestionPrincipalId string
param orchestratorPrincipalId string
param scalerPrincipalId string
param developerPrincipalId string

var roles = {
  dataOwner: '090c5cfd-751d-490a-894a-3ce6f1109419'
  dataReceiver: '4f6d3b9b-027b-4f4c-9142-0e5a2a2247e0'
  dataSender: '69a216fc-b8fb-44d8-bc22-1f3c2cd27a39'
}

var topicSenders = [ingestionPrincipalId, orchestratorPrincipalId]

resource namespace 'Microsoft.ServiceBus/namespaces@2024-01-01' = {
  name: name
  location: location
  tags: tags
  sku: { name: 'Standard', tier: 'Standard' } // Basic has no topics.
  properties: {
    disableLocalAuth: true // No SAS connection strings.
    minimumTlsVersion: '1.2'
  }
}

resource ingestionQueue 'Microsoft.ServiceBus/namespaces/queues@2024-01-01' = {
  parent: namespace
  name: 'doc-ingestion-queue'
  properties: {
    lockDuration: 'PT5M' // Extraction of a long PDF takes minutes, not seconds.
    maxDeliveryCount: 5 // After five failed attempts the message moves to the dead-letter queue.
    deadLetteringOnMessageExpiration: true
    defaultMessageTimeToLive: 'P7D'
  }
}

resource workflowTopic 'Microsoft.ServiceBus/namespaces/topics@2024-01-01' = {
  parent: namespace
  name: 'review-workflow-topic'
  properties: {
    defaultMessageTimeToLive: 'P7D'
    requiresDuplicateDetection: true
    duplicateDetectionHistoryTimeWindow: 'PT10M'
  }
}

resource orchestratorSubscription 'Microsoft.ServiceBus/namespaces/topics/subscriptions@2024-01-01' = {
  parent: workflowTopic
  name: 'orchestrator-sub'
  properties: {
    lockDuration: 'PT5M'
    maxDeliveryCount: 5
    deadLetteringOnMessageExpiration: true
    deadLetteringOnFilterEvaluationExceptions: true
  }
}

// Every new subscription gets a rule called $Default that matches all messages.
// Reusing that name replaces it instead of adding a second rule beside it.
resource orchestratorRule 'Microsoft.ServiceBus/namespaces/topics/subscriptions/rules@2024-01-01' = {
  parent: orchestratorSubscription
  name: '$Default'
  properties: {
    filterType: 'CorrelationFilter'
    correlationFilter: { label: 'request.ingested' }
  }
}

resource gatewayUiSubscription 'Microsoft.ServiceBus/namespaces/topics/subscriptions@2024-01-01' = {
  parent: workflowTopic
  name: 'gateway-ui-sub'
  properties: {
    lockDuration: 'PT30S'
    maxDeliveryCount: 3
    defaultMessageTimeToLive: 'PT15M' // A progress update from an hour ago has no value.
    deadLetteringOnMessageExpiration: false
  }
}

resource gatewayUiRule 'Microsoft.ServiceBus/namespaces/topics/subscriptions/rules@2024-01-01' = {
  parent: gatewayUiSubscription
  name: '$Default'
  properties: {
    filterType: 'CorrelationFilter'
    correlationFilter: { label: 'workflow.progress' }
  }
}

resource ingestionReceivesQueue 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: ingestionQueue
  name: guid(ingestionQueue.id, ingestionPrincipalId, roles.dataReceiver)
  properties: {
    principalId: ingestionPrincipalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roles.dataReceiver)
  }
}

resource orchestratorReceives 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: orchestratorSubscription
  name: guid(orchestratorSubscription.id, orchestratorPrincipalId, roles.dataReceiver)
  properties: {
    principalId: orchestratorPrincipalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roles.dataReceiver)
  }
}

resource gatewayReceives 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: gatewayUiSubscription
  name: guid(gatewayUiSubscription.id, gatewayPrincipalId, roles.dataReceiver)
  properties: {
    principalId: gatewayPrincipalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roles.dataReceiver)
  }
}

resource workersSendToTopic 'Microsoft.Authorization/roleAssignments@2022-04-01' = [
  for principalId in topicSenders: {
    scope: workflowTopic
    name: guid(workflowTopic.id, principalId, roles.dataSender)
    properties: {
      principalId: principalId
      principalType: 'ServicePrincipal'
      roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roles.dataSender)
    }
  }
]

// The scale rules read queue lengths, which Service Bus treats as a management operation.
// That needs Data Owner, so a separate identity holds it and only on these two entities.
resource scalerReadsQueueLength 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: ingestionQueue
  name: guid(ingestionQueue.id, scalerPrincipalId, roles.dataOwner)
  properties: {
    principalId: scalerPrincipalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roles.dataOwner)
  }
}

resource scalerReadsTopicLength 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: workflowTopic
  name: guid(workflowTopic.id, scalerPrincipalId, roles.dataOwner)
  properties: {
    principalId: scalerPrincipalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roles.dataOwner)
  }
}

resource developerOwnsData 'Microsoft.Authorization/roleAssignments@2022-04-01' = if (!empty(developerPrincipalId)) {
  scope: namespace
  name: guid(namespace.id, developerPrincipalId, roles.dataOwner)
  properties: {
    principalId: developerPrincipalId
    principalType: 'User'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roles.dataOwner)
  }
}

output name string = namespace.name
output fullyQualifiedNamespace string = '${namespace.name}.servicebus.windows.net'
output ingestionQueueName string = ingestionQueue.name

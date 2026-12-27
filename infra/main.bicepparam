using './main.bicep'

param environmentName = 'dev'
param allowedOrigins = ['http://localhost:5173']

param chatModelName = 'gpt-5.4-mini'
param chatModelVersion = '2026-03-17'
param chatCapacity = 200
param embeddingCapacity = 50

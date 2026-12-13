# api-status
api:
ANY /Status/Index/{id?} > StatusController.Index
GET /Status/Version/{id?} > StatusController.Version
locations:
StatusController.Index src/SampleShop.Api/Controllers/StatusController.cs:8
StatusController.Version src/SampleShop.Api/Controllers/StatusController.cs:10

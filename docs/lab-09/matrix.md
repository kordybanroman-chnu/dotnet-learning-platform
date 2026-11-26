| Endpoint | admin | manager | user | guest |
| --- | --- | --- | --- | --- |
| GET /api/enrollments | 200 | 200 | 200 | 403 |
| POST /api/enrollments | 201 | 403 | 201 | 403 |
| POST /api/enrollments/{id}/confirm | 204 | 204 | 403 | 403 |
| POST /api/enrollments/{id}/cancel | 204 | 403 | 403 | 403 |
| PUT /api/enrollments/{id} | 204 | 204 | 403 | 403 |
| DELETE /api/enrollments/{id} | 204 | 403 | 403 | 403 |
| GET /api/courses | 200 | 200 | 200 | 200 |
| POST /api/courses | 201 | 403 | 403 | 403 |
| PUT /api/courses/{id}/price | 204 | 204 | 403 | 403 |
| DELETE /api/courses/{id} | 404 | 403 | 403 | 403 |
| POST /api/courses/{id}/publish | 204 | 204 | 403 | 403 |
| GET /api/payments | 200 | 403 | 403 | 403 |
| POST /api/payments/process | 201 | 403 | 403 | 403 |
| POST /api/payments/refund | 404 | 403 | 403 | 403 |

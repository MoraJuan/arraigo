# Deploy en Railway

> **Estado:** configuración preparada pero **todavía no probada** en Railway (falta autorizar la cuenta). Si un paso falla, anotalo acá.

Son tres servicios en un mismo proyecto de Railway:

| Servicio | Origen | Config |
|---|---|---|
| `postgres` | Plantilla PostgreSQL de Railway | — |
| `api` | Este repo, raíz `/` | `deploy/railway.api.json` |
| `web` | Este repo, root directory `web` | `deploy/railway.web.json` |

## 1. Postgres
New → Database → PostgreSQL.

## 2. API
1. New → GitHub Repo → `arraigo`. En *Settings → Config-as-code* poné `deploy/railway.api.json`.
2. Agregá un **Volume** montado en `/data`. Ahí se guardan los PDFs de la demo y los archivos subidos, que tienen que sobrevivir a cada deploy.
3. Cargá estas variables:

```
ConnectionStrings__Default=Host=${{postgres.PGHOST}};Port=${{postgres.PGPORT}};Database=${{postgres.PGDATABASE}};Username=${{postgres.PGUSER}};Password=${{postgres.PGPASSWORD}}
Jwt__Key=<64 caracteres aleatorios>
Auth__CookieSameSite=None
Storage__Provider=Local
Storage__Root=/data/files
Extraction__FakeDataDirectory=/data/demo-docs
Extraction__Provider=Fake
Rules__Directory=/app/rules
Cors__Origins__0=https://<dominio-del-servicio-web>
ASPNETCORE_ENVIRONMENT=Production
```

Para usar almacenamiento de objetos (S3 / Cloudflare R2 / MinIO) en lugar del volumen local, cambiá `Storage__Provider=S3` y cargá `Storage__S3__Bucket`, `Storage__S3__Region`, `Storage__S3__ServiceUrl`, `Storage__S3__AccessKey` y `Storage__S3__SecretKey`.

Para leer documentos reales con IA, cambiá a `Extraction__Provider=Llm` y elegí el modelo con `Extraction__Llm__Provider` (`Anthropic` u `OpenAI`) y `Extraction__Llm__Model`. Cargá la clave como variable secreta: `ANTHROPIC_API_KEY`, u `OPENAI_API_KEY` para OpenAI y endpoints compatibles (en ese caso, `Extraction__Llm__Endpoint` apunta al servicio).

Para enviar correos reales de vencimientos y observaciones, configurá `Notifications__Provider=Resend` (con `Notifications__Resend__ApiKey`) o `Notifications__Provider=Smtp` (con `Notifications__Smtp__*`).

4. Settings → Networking → *Generate Domain*.

En el primer arranque, `scripts/railway-start.sh` corre el seed con `--if-empty`: crea la demo solo si la base está vacía y después levanta la API. Para regenerar la demo desde cero hay que borrar el volumen y la base, o correr el seed sin `--if-empty`.

## 3. Web
1. New → GitHub Repo → `arraigo`, con *Root Directory* `web` y config `deploy/railway.web.json` (la ruta es relativa a la raíz del repo: `/deploy/railway.web.json`).
2. Variable: `NEXT_PUBLIC_API_URL=https://<dominio-del-servicio-api>`. Se usa al compilar, así que si cambia hay que hacer un redeploy.
3. Generá el dominio y copialo en `Cors__Origins__0` de la API.

## Verificación
- `https://<api>/health` responde `Healthy`.
- `https://<api>/swagger` muestra los endpoints.
- En la web, el login con `minera@demo.com` / `Demo1234!` muestra el tablero.

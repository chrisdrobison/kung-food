{{/* Cut to 40, so the blob store's StatefulSet name stays under the 52 its pods' revision label allows. */}}
{{- define "kung-food.fullname" -}}
{{- if contains .Chart.Name .Release.Name -}}
{{- .Release.Name | trunc 40 | trimSuffix "-" -}}
{{- else -}}
{{- printf "%s-%s" .Release.Name .Chart.Name | trunc 40 | trimSuffix "-" -}}
{{- end -}}
{{- end -}}

{{- define "kung-food.selectorLabels" -}}
app.kubernetes.io/name: {{ .Chart.Name }}
app.kubernetes.io/instance: {{ .Release.Name }}
{{- end -}}

{{- define "kung-food.labels" -}}
helm.sh/chart: {{ .Chart.Name }}-{{ .Chart.Version }}
{{ include "kung-food.selectorLabels" . }}
app.kubernetes.io/version: {{ .Values.image.tag | default .Chart.AppVersion | quote }}
app.kubernetes.io/managed-by: {{ .Release.Service }}
{{- end -}}

{{- define "kung-food.serviceAccountName" -}}
{{- .Values.serviceAccount.name | default (ternary (include "kung-food.fullname" .) "default" .Values.serviceAccount.create) -}}
{{- end -}}

{{- define "kung-food.origin" -}}
{{- if .Values.origin -}}
{{- .Values.origin | trimSuffix "/" -}}
{{- else if eq .Values.host "localhost" -}}
http://localhost:8080
{{- else -}}
https://{{ .Values.host }}
{{- end -}}
{{- end -}}

{{- define "kung-food.blobstoreUrl" -}}
http://{{ include "kung-food.fullname" . }}-blobstore:7070
{{- end -}}

{{- define "kung-food.bucket" -}}
{{- (.Values.settings | default dict).BlobStore__Bucket | default "blobs" -}}
{{- end -}}

{{/* The Service the pgvector chart makes, by its own naming rule. */}}
{{- define "kung-food.postgresHost" -}}
{{- $name := .Values.postgres.nameOverride | default "postgres" -}}
{{- if .Values.postgres.fullnameOverride -}}
{{- .Values.postgres.fullnameOverride | trunc 63 | trimSuffix "-" -}}
{{- else if contains $name .Release.Name -}}
{{- .Release.Name | trunc 63 | trimSuffix "-" -}}
{{- else -}}
{{- printf "%s-%s" .Release.Name $name | trunc 63 | trimSuffix "-" -}}
{{- end -}}
{{- end -}}

{{/* The connection string without a user or password; Npgsql reads the password from PGPASSWORD. */}}
{{- define "kung-food.database" -}}
{{- if .Values.postgres.enabled -}}
Host={{ include "kung-food.postgresHost" . }};Port={{ .Values.postgres.service.port }};Database={{ .Values.postgres.postgresql.database }}
{{- else -}}
{{- with .Values.externalDatabase -}}
Host={{ .host }};Port={{ .port }};Database={{ .database }}{{ with .connectionOptions }};{{ . }}{{ end }}
{{- end -}}
{{- end -}}
{{- end -}}

{{- define "kung-food.validate" -}}
{{- if not .Values.host -}}
{{- fail "Set host to the site's host name, such as recipes.example.com." -}}
{{- end -}}
{{- if or (contains "/" .Values.host) (contains ":" .Values.host) -}}
{{- fail (printf "host is %q: give the host name alone, with no scheme, port or path. For another port, also set origin." .Values.host) -}}
{{- end -}}
{{- if .Values.postgres.enabled -}}
{{- $existing := .Values.postgres.postgresql.existingSecret -}}
{{- if or (not $existing.enabled) (ne $existing.name .Values.secrets.name) -}}
{{- fail (printf "postgres.postgresql.existingSecret must be enabled and name the same Secret as secrets.name (%q)." .Values.secrets.name) -}}
{{- end -}}
{{- if eq (include "kung-food.fullname" .) (include "kung-food.postgresHost" .) -}}
{{- fail (printf "The release name %q gives the API and Postgres the same Service name: choose another, or set postgres.fullnameOverride." .Release.Name) -}}
{{- end -}}
{{- else -}}
{{- if not .Values.externalDatabase.host -}}
{{- fail "postgres.enabled is false: set externalDatabase.host to your Postgres server." -}}
{{- end -}}
{{- if not .Values.externalDatabase.ownerPasswordSecret.name -}}
{{- fail "postgres.enabled is false: set externalDatabase.ownerPasswordSecret.name to a Secret with the password of externalDatabase.ownerUsername." -}}
{{- end -}}
{{- end -}}
{{- end -}}

{{- define "kung-food.blobCredentials" -}}
- name: AWS_ACCESS_KEY_ID
  valueFrom:
    secretKeyRef:
      name: {{ .Values.secrets.name }}
      key: blob-access-key
- name: AWS_SECRET_ACCESS_KEY
  valueFrom:
    secretKeyRef:
      name: {{ .Values.secrets.name }}
      key: blob-secret-key
{{- end -}}

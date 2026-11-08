# Spec Delta: EventEditor

## ADDED Requirements

### Requirement: Structured EventEditor request diagnostics

EventEditor MUST write structured request diagnostics to its existing unified log stream. Request completion events MUST include the HTTP method, safe route template, resulting status code, elapsed time, and trace or correlation identifier where available. Validation and authorization rejections SHOULD be distinguishable from unexpected failures. This requirement MUST NOT change the existing log endpoint or its authentication policy.

#### Scenario: Successful API request is diagnosed

- **WHEN** an API request completes successfully
- **THEN** the unified log contains a structured completion event with method, route, status code, elapsed time, and trace/correlation identifier where available

#### Scenario: API request fails unexpectedly

- **WHEN** an API action or middleware fails with an unexpected exception or returns a server-error status
- **THEN** the unified log contains an error event with the operation context, resulting status, trace/correlation identifier, and a safe exception category/type where available; exception messages and stack traces MUST NOT be included

#### Scenario: Request is rejected by validation or authorization

- **WHEN** a request is rejected by model validation or authentication/authorization
- **THEN** the log records a distinguishable warning/security-relevant outcome without logging the bearer token, credentials, or arbitrary request body

#### Scenario: Existing log download is used

- **WHEN** an authorized client downloads a daily EventEditor log
- **THEN** the existing endpoint, filename, authentication policy, daily rolling behavior, and retention policy remain unchanged

### Requirement: Diagnose dependency and multi-step operation failures

EventEditor MUST log failed downstream calls and failures in critical or multi-step operations with safe operation context. Exception details MUST be included where applicable, without changing the API response contract or business-effect sequence.

#### Scenario: Downstream dependency fails

- **WHEN** EventEditor receives a failed response from Users, Proxy, or an FTP-backed operation, or a downstream call throws/times out
- **THEN** the log identifies the dependency, operation, safe status/error category, and trace/correlation identifier where available; sensitive headers, arbitrary dependency error bodies, exception messages, and body content are omitted

#### Scenario: Multi-step operation partially completes

- **WHEN** a critical operation has completed one or more steps and a later step fails or a rollback is attempted
- **THEN** the log identifies the operation and failed/completed stage, and records rollback outcome without logging sensitive payloads

### Requirement: Exclude sensitive data from EventEditor logs

EventEditor logs MUST NOT contain credentials, bearer tokens, secret values, arbitrary request or response bodies, or uploaded file contents. Only explicitly safe identifiers and bounded metadata MAY be recorded.

#### Scenario: Sensitive data is present in an operation

- **WHEN** an operation includes authorization headers, secrets, personal or business payloads, or file content
- **THEN** those values and raw payloads are not written to application logs; only explicitly safe identifiers and bounded metadata are recorded
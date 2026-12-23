---
title: REST API
parent: 中文
nav_order: 10
lang: zh
description: >-
  面向 Active Directory 与 LDAP 的 Nelsar.Axia REST API：认证、请求头、分页、错误处理以及所有端点详情。
---

# REST API

所有端点均位于 `/api/v1` 路径下。请求和响应均采用 camelCase 属性名的 JSON 格式。
在 Development 环境中，OpenAPI 描述和 Swagger UI 位于 `/swagger`；它们由代码生成，
因此始终与代码保持一致。

## 约定

### 认证

先登录，然后将令牌作为 Bearer Token 发送：

```bash
TOKEN=$(curl -s -X POST http://localhost:5063/api/v1/auth/login \
  -H 'Content-Type: application/json' \
  -d '{"email":"admin.demo","password":"Axia-Demo-1"}' | jq -r .token)

curl -s http://localhost:5063/api/v1/users/search?filter=petrov \
  -H "Authorization: Bearer $TOKEN"
```

令牌有效期由 `Jwt:ExpiresInMinutes`（60）决定。不提供刷新机制；遇到 `401` 时请重新登录。

### 请求头

| 请求头 | 方向 | 用途 |
| --- | --- | --- |
| `Authorization: Bearer <token>` | 请求 | 除登录、注册和 `providers/selectable` 外的所有端点。 |
| `X-LDAP-Provider-Id: <id>` | 请求 | 指定目录。登录时：用于指定验证密码的目录。登录后：可选，但必须与签发该令牌的目录一致。 |
| `Accept-Language: ru` | 请求 | 响应中消息的语言：`en`、`ru`、`kk`、`de`、`es`、`fr`、`zh`、`ar`、`he`。 |
| `X-Correlation-ID` | 请求与响应 | 请求 ID。每个响应都会返回该头；如果您发送了自定义值（简短的字母数字字符串），则会使用该值。报告问题时请提供此 ID；该请求的每条日志均带有此 ID。 |
| `Cache-Control: no-store`, `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`, `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'` | 响应 | 包含在每个响应中（包括错误和拒绝响应）：API 返回的任何内容都不得被缓存、MIME 嗅探、嵌入 frame 或渲染。响应中不包含 `Server` 头。 |
| `Retry-After` | 响应 | 在 `429` 和 `503` 响应中：距离可再次接收请求的秒数。 |

### 分页

组、组织单位、计算机、用户搜索以及审计日志的列表端点接收以下查询参数：

| 查询参数 | 默认值 | |
| --- | --- | --- |
| `filter` | — | 自由文本；详见各端点说明 |
| `pageSize` | `50` | 1–200；超出此范围将返回 `400` |
| `pageToken` | — | 来自上一页响应的 `pageToken` |

并返回：

```json
{
  "items": [ … ],
  "pageSize": 200,
  "pageToken": "MjAw",
  "hasMore": true,
  "isComplete": true
}
```

- 使用返回的 `pageToken` 持续请求，直到 `hasMore` 为 `false`。
- 该令牌是不透明的（当前为偏移量）。翻页期间如果有条目被添加或删除，可能会导致结果发生偏移。
- `isComplete: false` 表示目录在中途停止了底层读取（服务器限制或连接中断）：
  返回的条目是真实存在的，但结果集未涵盖整个目录。

`GET /api/v1/users` 是例外：一次返回整个目录，`{ "items": [...], "isComplete": true }`。

### ID

用户、组、组织单位和计算机均拥有一个由条目派生（而非持久化存储）的 GUID `id`。当条目
被重命名或移动时，该 ID 会随之改变；使用过期的 ID 将返回 `404`。

### 错误

错误响应携带包含人类可读 `message` 字段的 JSON 响应体，使用请求指定的语言：

```json
{ "message": "The directory rejected the creation of the entry." }
```

模型绑定失败（缺少必填字段、类型错误）则改用 ASP.NET Core 标准的验证问题详情格式
（按字段列出 `errors`）。

| 状态码 | 含义 |
| --- | --- |
| `400` | 无效输入：验证失败、DN 或地址格式错误、未知的目录 ID、空批处理请求。 |
| `401` | 未登录、令牌过期或无效，或登录时密码错误。 |
| `403` | 已登录，但缺少相应权限，或目标对象受保护。不会说明具体缺少哪项权限。 |
| `404` | 条目不存在（或条目重命名后 ID 已过期）。 |
| `409` | 与目录当前状态冲突：条目已存在、组织单位非空、地址已被占用。 |
| `429` | 触发速率限制。`Retry-After` 指示限流窗口何时重新开放。 |
| `501` | 当前目录提供程序不支持此操作（如 `ActiveDirectory` 上的组操作）。 |
| `502` | 目录问题：无法连接、配置有误或拒绝了该操作。 |
| `503` | 批量任务队列已满。未入队任何任务；`Retry-After` 指示何时可重新发送请求。 |
| `500` | 其他所有错误；返回通用消息，详细信息记录在对应关联 ID 下的日志中。 |

错误消息绝不会包含具体账户名称；所有错误也会同时写入日志。

## 端点

所需权限列于表中。*anon* = 无需令牌。

### 认证

| 方法 | 路径 | | |
| --- | --- | --- | --- |
| POST | `/auth/login` | anon，受速率限制 | 登录。 |
| POST | `/auth/register` | anon，受速率限制；除非启用 `Auth:AllowSelfRegistration`，否则关闭 | 创建账户。 |
| GET | `/me/permissions` | 已登录 | 当前调用者的权限。 |

`POST /auth/login`

```json
// 请求
{ "email": "admin.demo", "password": "Axia-Demo-1" }

// 200
{
  "token": "eyJ…",
  "user": {
    "id": "e90883d9-…", "email": "admin.demo@example.org", "username": "admin.demo",
    "name": "Aigerim Admin", "role": "Admin",
    "dn": "uid=admin.demo,ou=people,dc=example,dc=org",
    "groups": [ "cn=axia-admins,ou=groups,dc=example,dc=org" ]
  },
  "permissions": [ "users.read", "users.list", … ]
}
```

`email` 接受任何登录名。登录名或密码错误时返回 `401`，但不会说明具体是哪一项错误。

`POST /auth/register`：`{ "email", "name", "password" }` → 返回 `201` 及用户对象。

### 用户

| 方法 | 路径 | 权限 | |
| --- | --- | --- | --- |
| GET | `/users` | `users.list` | 所有用户；`{ items, isComplete }` |
| GET | `/users/search` | `users.read` | 分页；`filter` 匹配 mail、姓名、uid、sAMAccountName、UPN |
| GET | `/users/{id}` | `users.read` | 单个用户 |
| GET | `/users/{id}/attributes` | `users.read` | `{ id, dn, attributes: [{ name, values, isBinary, isRedacted }] }` |
| POST | `/users` | `users.create` | `{ email, name, password }` → `201` |
| PUT | `/users/{id}` | `users.update` | `{ name, email?, password? }` → `200` |
| DELETE | `/users/{id}` | `users.delete` | `204` |
| POST | `/users/bulk/sync` | `users.bulk` (+ create/update) | 行数组 → `207`，包含每行的处理结果 |
| POST | `/users/bulk` | `users.bulk` (+ create/update) | 行数组 → `202 { jobId }` |
| GET | `/users/bulk/status/{jobId}` | `users.bulk` | 任务状态；未知（或因重启而丢失）则返回 `404` |
| POST | `/users/generate` | `users.generate` | 登录名生成器 |

用户：

```json
{ "id": "…", "email": "…", "username": "…", "name": "…", "role": "User", "dn": "…", "groups": [ "…" ] }
```

批量操作行：`{ "operation": "create" | "update", "email", "name", "password"?, "newEmail"? }`。
批量操作响应：

```json
{
  "jobId": "…", "state": "completed",
  "completedCount": 2, "failedCount": 1, "errorMessage": null,
  "items": [ { "email": "…", "status": "completed" | "failed", "message": "…", "user": { … } } ]
}
```

生成器请求：`{ pattern?, rawText?, regexPattern?, usernameTemplate?, transliterate, checkConflicts, maxItems }`。
响应：`{ items: [...], count, details?: [{ value, exists }] }`。参见
[功能特性 → 登录名生成器](features.md#登录名生成器)。

### 组

| 方法 | 路径 | 权限 | |
| --- | --- | --- | --- |
| GET | `/groups` | `groups.read` | 分页；按名称、DN、描述进行 `filter` 过滤 |
| GET | `/groups/{id}` | `groups.read` | |
| POST | `/groups` | `groups.manage` | `{ name, parentDistinguishedName, description, memberDistinguishedNames: [...] }` → `201` |
| PUT | `/groups/{id}` | `groups.manage` | `{ name, parentDistinguishedName, description, memberDistinguishedNames }` 中的任意字段；省略的字段保持不变；如果传入成员列表，则整批替换成员 |
| DELETE | `/groups/{id}` | `groups.manage` | `204` |

```json
{ "id": "…", "name": "axia-admins", "distinguishedName": "cn=axia-admins,ou=groups,dc=example,dc=org",
  "parentDistinguishedName": "ou=groups,dc=example,dc=org", "description": "…", "members": [ "…" ] }
```

### 组织单位

| 方法 | 路径 | 权限 | |
| --- | --- | --- | --- |
| GET | `/organizational-units` | `orgunits.read` | 分页；按名称、DN、描述进行 `filter` 过滤 |
| GET | `/organizational-units/{id}` | `orgunits.read` | |
| POST | `/organizational-units` | `orgunits.manage` | `{ name, parentDistinguishedName, description }` → `201` |
| PUT | `/organizational-units/{id}` | `orgunits.manage` | 上述任意字段；更改名称或父级将重命名或移动该组织单位 |
| DELETE | `/organizational-units/{id}` | `orgunits.manage` | `204`；若非空则返回 `409` |

### 计算机

| 方法 | 路径 | 权限 | |
| --- | --- | --- | --- |
| GET | `/computers` | `computers.read` | 分页；按名称、DN、描述、DNS 名称、操作系统进行 `filter` 过滤 |
| GET | `/computers/{id}` | `computers.read` | |
| POST | `/computers` | `computers.manage` | `{ name, parentDistinguishedName, description, dnsHostName }` → `201` |
| PUT | `/computers/{id}` | `computers.manage` | `{ name, parentDistinguishedName, description, dnsHostName, enabled }` 中的任意字段 |
| DELETE | `/computers/{id}` | `computers.manage` | `204`；吊销已加域计算机的信任关系 |

```json
{ "id": "…", "name": "ALA-WS-00001", "distinguishedName": "…", "parentDistinguishedName": "…",
  "description": "…", "dnsHostName": "ala-ws-00001.example.org",
  "operatingSystem": "Windows 11 Enterprise", "operatingSystemVersion": "10.0 (22631)", "enabled": true }
```

对于没有 `userAccountControl` 的条目（RFC 4519 `device`），`enabled` 为 `null`。

### 目录

| 方法 | 路径 | 权限 | |
| --- | --- | --- | --- |
| GET | `/providers/selectable` | anon，受速率限制 | 活动目录的 `[{ id, name }]` 列表 |
| GET | `/providers` | `providers.manage` | 所有目录 |
| GET | `/providers/{id}` | `providers.manage` | |
| POST | `/providers` | `providers.manage` | → `201` |
| PUT | `/providers/{id}` | `providers.manage` | |
| DELETE | `/providers/{id}` | `providers.manage` | `204` |

创建/更新请求体：

```json
{
  "name": "Corp AD", "host": "dc01.corp.example.com", "port": 636, "security": "Ldaps",
  "providerType": "StandardLdap", "isActive": true, "failoverHosts": "dc02.corp.example.com,dc03.corp.example.com",
  "baseDn": "DC=corp,DC=example,DC=com", "adminUsername": "svc-axia@corp.example.com",
  "adminPassword": "…",
  "userSearchFilter": "(&(objectClass=person)(|(uid={0})(sAMAccountName={0})(userPrincipalName={0})(mail={0})))",
  "userSearchPageSize": 500
}
```

`adminPassword` 为只写字段，绝不会在响应中返回。更新时省略该字段可保留已存储的密码，
但更改主机、端口或故障转移主机时必须重新提供该密码。

### 角色映射与角色

| 方法 | 路径 | 权限 | |
| --- | --- | --- | --- |
| GET | `/role-mappings` | `roles.manage` | `[{ id, providerId, groupName, roleName, priority, identifiesGroupByNameOnly }]` |
| GET | `/role-mappings/{id}` | `roles.manage` | |
| POST | `/role-mappings` | `roles.manage` | `{ providerId?, groupName (DN), roleName, priority }` → `201` |
| PUT | `/role-mappings/{id}` | `roles.manage` | 请求体同上 |
| DELETE | `/role-mappings/{id}` | `roles.manage` | `204` |
| GET | `/roles` | `roles.manage` | `{ permissions: [...all], roles: [{ roleName, permissions, isEditable }] }` |
| PUT | `/roles/{roleName}/permissions` | `roles.manage` | `{ permissions: [...] }`：替换该角色的权限集合 |

### 速率限制

| 方法 | 路径 | 权限 | |
| --- | --- | --- | --- |
| GET | `/rate-limit-settings` | `ratelimits.manage` | `[{ id, policyName, permitLimit, windowSeconds, queueLimit, enabled }]` |
| GET | `/rate-limit-settings/{policyName}` | `ratelimits.manage` | |
| PUT | `/rate-limit-settings/{policyName}` | `ratelimits.manage` | `{ permitLimit ≥ 1, windowSeconds ≥ 1, queueLimit ≥ 0, enabled }` |

### 审计

| 方法 | 路径 | 权限 | |
| --- | --- | --- | --- |
| GET | `/audit-events` | `audit.read` | 分页，按最新时间倒序：`{ id, eventType, objectId, objectDn, actor, action, success, details, timestamp }` |

## 脚本示例

分页遍历所有计算机：

```bash
token=""; while :; do
  page=$(curl -s -H "Authorization: Bearer $TOKEN" \
    "http://localhost:5063/api/v1/computers?pageSize=200${token:+&pageToken=$token}")
  echo "$page" | jq -r '.items[].name'
  [ "$(echo "$page" | jq -r .hasMore)" = "true" ] || break
  token=$(echo "$page" | jq -r .pageToken)
done
```

将批量任务加入队列并等待其完成：

```bash
job=$(curl -s -X POST http://localhost:5063/api/v1/users/bulk \
  -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
  -d @batch.json | jq -r .jobId)

until state=$(curl -s -H "Authorization: Bearer $TOKEN" \
        http://localhost:5063/api/v1/users/bulk/status/$job | jq -r .state);
      [ "$state" = completed ] || [ "$state" = failed ]; do sleep 2; done
```

禁用一台计算机：

```bash
curl -s -X PUT http://localhost:5063/api/v1/computers/$ID \
  -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
  -d '{"enabled": false}'
```

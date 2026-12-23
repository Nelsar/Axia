---
title: 功能特性
parent: 中文
nav_order: 9
lang: zh
description: >-
  用户、批量操作、登录名生成器、组、组织单位、计算机、审计日志、速率限制以及 Nelsar.Axia 控制台。
---

# 功能特性

按功能模块介绍应用的全部能力。每个部分均列出了所需的权限、背后的 API 端点以及对应的控制台页面。端点的详细信息请参阅 [REST API](api.md) 参考。

- [登录](#登录)
- [用户](#用户)
- [批量操作](#批量操作)
- [登录名生成器](#登录名生成器)
- [组](#组)
- [组织单位](#组织单位)
- [计算机](#计算机)
- [目录（提供程序）](#目录提供程序)
- [角色映射与角色权限](#角色映射与角色权限)
- [速率限制](#速率限制)
- [审计日志](#审计日志)
- [控制台](#控制台)
- [语言](#语言)

## 登录

`POST /api/v1/auth/login` · 无需权限 · 受速率限制（`auth-login`：每个地址每分钟 5 次；`auth-login-account`：每个账户每 15 分钟最多 5 次失败）

- 字段 `email` 可接收任意登录名：`uid`、`sAMAccountName`、`userPrincipalName` 或电子邮件地址。查找方式请参阅[目录 → 账户](directories.md#accounts)。
- 密码通过以该账户身份绑定到目录来进行校验。本应用从不存储或直接比对密码。
- 当配置了多个目录时，控制台会提供选择器；API 则通过 `X-LDAP-Provider-Id` 指定。
- 响应中包含令牌、用户信息（姓名、电子邮件、DN、所属组、角色）以及当前权限。
- 无论成功与否，每次登录尝试都会记入审计日志。

**自助注册**：`POST /api/v1/auth/register` 允许未经身份验证的调用方创建目录账户。除非设置 `Auth:AllowSelfRegistration=true`，否则默认关闭。请保持其关闭状态。

## 用户

| 操作 | 权限 | 端点 |
| --- | --- | --- |
| 搜索 | `users.read` | `GET /api/v1/users/search?filter=&pageSize=&pageToken=` |
| 读取单个用户 | `users.read` | `GET /api/v1/users/{id}` |
| 读取全部原始属性 | `users.read` | `GET /api/v1/users/{id}/attributes` |
| 列出全部用户 | `users.list` | `GET /api/v1/users` |
| 创建 | `users.create` | `POST /api/v1/users` |
| 编辑姓名、电子邮件、密码 | `users.update` | `PUT /api/v1/users/{id}` |
| 删除 | `users.delete` | `DELETE /api/v1/users/{id}` |

**搜索**会按空格、逗号和分号拆分输入文本，并将每个词条作为 `mail`、`displayName`、`cn`、`uid`、`sAMAccountName`、`userPrincipalName`、`givenName` 或 `sn` 的子串进行匹配。搜索在目录中执行，随后对结果进行分页。

**列出全部用户**会在单个响应中读取整个目录（不分页）；如果目录在中途终止了遍历，则返回 `isComplete: false`。

**原始属性**以目录自身的属性名称展示条目的所有属性。二进制值会被标记；凭据类属性（密码、LAPS）的值会被隐藏并标记为 `isRedacted`。

**创建**接收姓名、电子邮件和密码，并在 `uid=<local part>,<BaseDn>` 下写入一个 `inetOrgPerson`；请参阅[写入内容](directories.md#new-accounts)（其中包含 Active Directory 的注意事项）。若电子邮件已被使用，或登录名已被其他条目占用、或仍被某个 `posixGroup` 列为成员，则会返回 `409`（请参阅[组成员身份](directories.md#group-membership)）。

**编辑**可修改 `displayName`、`mail` 和/或密码。登录名（RDN、`uid`）不会随电子邮件一起更改。新的电子邮件不得属于其他账户。

**受保护目标**：当目标账户拥有的权限高于您、在目录中属于特权账户，或是绑定账户时，编辑、重置其密码以及删除该账户的操作都将被拒绝。请参阅[访问控制](access-control.md#protected-targets)。

尽管计算机和联系人在 AD 中也属于 `person` 条目，但它们绝不会出现在此处。

## 批量操作

`users.bulk`，同时创建行需要 `users.create`，更新行需要 `users.update`。

| 模式 | 端点 | 响应 |
| --- | --- | --- |
| 同步 | `POST /api/v1/users/bulk/sync` | `207 Multi-Status`，每行对应一条结果 |
| 排队 | `POST /api/v1/users/bulk` | `202 Accepted`，包含 `{ "jobId": "…" }` |
| 排队作业状态 | `GET /api/v1/users/bulk/status/{jobId}` | 状态、计数、逐行结果 |

一个批次由包含多行操作的 JSON 数组组成：

```json
[
  { "operation": "create", "email": "ivan.petrov@example.org", "name": "Ivan Petrov", "password": "S3cure-Pass!" },
  { "operation": "update", "email": "olga.sidorova@example.org", "name": "Olga Sidorova", "newEmail": "o.sidorova@example.org" },
  { "operation": "update", "email": "john.smith@example.org", "name": "John Smith", "password": "N3w-Pass!" }
]
```

| 字段 | create | update |
| --- | --- | --- |
| `operation` | `"create"`（默认） | `"update"` |
| `email` | 新账户的邮箱地址 | 用于查找要修改的账户 |
| `name` | 必填 | 必填；新的显示名称 |
| `password` | 必填 | 可选；设置新密码 |
| `newEmail` | — | 可选；更改邮箱地址 |

行为说明：

- **各行相互独立。** 出错的行会单独失败并附带错误信息；其余行继续执行。每行的结果为 `completed` 或 `failed`。
- **权限按批次校验**，校验发生在提交时（以及排队作业执行时，以提交该作业的用户身份再次校验）：包含创建行的批次需要 `users.create`，包含更新行的需要 `users.update`。受保护目标检查则按行执行。
- **每一行都会记入审计日志**，记录在提交者名下，包括密码重置操作。
- **排队作业保存在内存中。** 如果 API 重启，这些作业将会丢失，且不会在多个实例间共享。作业状态包括：`pending`、`inprogress`、`completed`、`failed`。
- **批量大小限制。** 由于调用方需要等待结果，同步批次最多包含 100 行；排队批次最多包含 10,000 行，与单次生成器预览可产生的登录名数量一致。超出上限或为空将返回 `400`。
- **队列最多容纳 10 个作业**（不含正在运行的作业）。队列已满时将返回 `503` 及 `Retry-After`；此时没有任何内容入队，因此可以直接重新发送同一批次。
- **作业状态仅归属其所有者。** 只有将该作业加入队列且登录到同一目录的账户才能读取其状态；其他任何用户查询都会得到 `404`，如同作业不存在一样。

在控制台中位于*用户 → 批量操作*，可粘贴操作行、显示逐行结果并轮询排队作业的状态。

## 登录名生成器

`users.generate` · `POST /api/v1/users/generate`

为批量创建生成候选登录名，并可选择检查哪些登录名已存在。它不会写入任何数据。

### 通过掩码生成

`{a..b}` 范围会被展开并组合：

| 模式 | 生成结果 |
| --- | --- |
| `node-{01..03}` | `node-01`、`node-02`、`node-03`（零填充位数与较宽的一端保持一致） |
| `srv-{a..c}` | `srv-a`、`srv-b`、`srv-c` |
| `lab{1..2}-pc{01..02}` | `lab1-pc01`、`lab1-pc02`、`lab2-pc01`、`lab2-pc02` |

格式错误的范围（如 `{01-03}` 或降序的 `{03..01}`）会按原样保留。嵌套花括号不产生任何结果。

### 通过粘贴文本生成

在 `rawText` 中每行粘贴一条记录，在 `regexPattern` 中提供带有命名分组的正则表达式，并使用 `usernameTemplate` 构建每个登录名：

```json
{
  "rawText": "Иванов Игорь\nҚанат Әсел",
  "regexPattern": "^(?<lastname>\\S+)\\s+(?<firstname>\\S+)$",
  "usernameTemplate": "{firstname}.{lastname}",
  "transliterate": true,
  "checkConflicts": true,
  "maxItems": 100
}
```

→ `igor.ivanov`、`asel.qanat`，`details` 中每条均附带 `exists: true/false`。

- 若未提供模板，则使用完整匹配结果。
- `transliterate` 会将西里尔字母（包括哈萨克语字母）转写为拉丁字母（`Щербак` → `Shcherbak`，`Қанат` → `Qanat`）。
- 结果会去除首尾空白、转为小写并去重。
- 正则表达式对每行设有 500 毫秒超时；超时或不匹配的行将被跳过。对整段文本的总超时为 2 秒，超时后请求将被拒绝并返回 `400`。
- `maxItems`：1 至 10,000（默认 50）。
- 长度限制：`pattern` 和 `usernameTemplate` 最多 256 个字符，`regexPattern` 最多 512 个字符，`rawText` 最多 1,000,000 个字符。
- `checkConflicts` 会在目录中逐一查找每个登录名。如果目录不可达，请求会直接失败，而不会返回“无冲突”。

## 组

| 操作 | 权限 | 端点 |
| --- | --- | --- |
| 列出 / 搜索 | `groups.read` | `GET /api/v1/groups?filter=&pageSize=&pageToken=` |
| 读取单个组 | `groups.read` | `GET /api/v1/groups/{id}` |
| 创建 | `groups.manage` | `POST /api/v1/groups` |
| 重命名、移动、编辑描述、设置成员 | `groups.manage` | `PUT /api/v1/groups/{id}` |
| 删除 | `groups.manage` | `DELETE /api/v1/groups/{id}` |

- 列出基准 DN 下的 AD `group`、`groupOfNames` 和 `groupOfUniqueNames`。`posixGroup` 条目会用于角色成员身份判定，但**不会在此处列出**。
- 搜索会将每个词条与名称、DN 或描述进行匹配（所有词条均需匹配）。不会搜索成员的 DN。
- 成员均为 DN。**保存时会用提交的列表整体替换现有成员。** `groupOfNames` 不能为空（架构规则要求），因此 API 会拒绝为其提交空成员列表。
- 创建操作会写入一个至少包含一名成员的 `groupOfNames`。在 AD 中它**不是安全组**；请参阅[目录](directories.md#groups)。
- 修改或删除映射到您未完全拥有其权限的角色的组，或受保护的组，均会被拒绝。将组重命名为权限更高的映射所使用的名称同样会被拒绝。
- 针对 Windows `ActiveDirectory` 提供程序，所有组端点均返回 `501`。

## 组织单位

| 操作 | 权限 | 端点 |
| --- | --- | --- |
| 列出 / 搜索 | `orgunits.read` | `GET /api/v1/organizational-units?filter=&pageSize=&pageToken=` |
| 读取单个单位 | `orgunits.read` | `GET /api/v1/organizational-units/{id}` |
| 创建 | `orgunits.manage` | `POST /api/v1/organizational-units` |
| 重命名、移动、编辑描述 | `orgunits.manage` | `PUT /api/v1/organizational-units/{id}` |
| 删除 | `orgunits.manage` | `DELETE /api/v1/organizational-units/{id}` |

- 以扁平列表展示（名称、DN、父 DN、描述），而非树形结构。
- 父容器可以是基准 DN 内的任意容器，包括未出现在列表中的容器（例如基准 DN 本身，或当基准 DN 为域根时的 AD `CN=Users`）。父容器超出基准 DN 范围将返回 `400`；创建或移动组和计算机时同样适用此规则。
- 如果组织单位中仍包含条目，目录会拒绝删除操作并返回 `409`。不会执行递归删除。
- 重命名或移动组织单位时，会根据其内部包含的对象进行权限判断，因为其下的所有对象都会随之移动：如果其中包含映射到您未拥有其角色权限的组，或目录中的任何特权对象，除非您拥有全部权限，否则将返回 `403`；包含绑定账户的组织单位则完全不允许重命名或移动。请参阅[受保护目标](access-control.md#protected-targets)。
- `id` 由 DN 派生，因此重命名或移动后会随之改变。

## 计算机

| 操作 | 权限 | 端点 |
| --- | --- | --- |
| 列出 / 搜索 | `computers.read` | `GET /api/v1/computers?filter=&pageSize=&pageToken=` |
| 读取单个账户 | `computers.read` | `GET /api/v1/computers/{id}` |
| 预暂存账户 | `computers.manage` | `POST /api/v1/computers` |
| 重命名、移动、编辑描述、设置 DNS 名称、启用/禁用 | `computers.manage` | `PUT /api/v1/computers/{id}` |
| 删除 | `computers.manage` | `DELETE /api/v1/computers/{id}` |

- 列出 AD `computer` 和 RFC 4519 `device` 条目。显示名称、DN、DNS 名称、操作系统及版本、描述以及启用状态（对于没有该状态的 `device` 条目，显示为 `null`）。
- 搜索会匹配名称、DN、描述、DNS 名称和操作系统。
- 这些操作管理的是**目录条目，而非机器本身**。创建操作会预暂存一个账户，供机器在加入域时认领；重命名条目不会重命名机器；**删除操作会吊销已加入机器的域信任关系**，该机器必须重新加入域。
- 启用/禁用操作仅切换 `userAccountControl` 中的 `ACCOUNTDISABLE` 位。
- 域控制器（可写或只读）、关键系统对象，以及属于受保护组或带有 `adminCount` 的计算机，仅允许拥有全部权限的用户修改和删除；否则返回 `403`。
- 在 OpenLDAP 中创建计算机账户会失败；请参阅[目录](directories.md#computers-1)。

## 目录（提供程序）

`providers.manage` · `/api/v1/providers` · 控制台：*LDAP 提供程序*

添加、编辑、停用和删除存储在数据库中的目录。包含字段：名称、主机、端口、连接安全（`Ldaps`/`StartTls`/`None`）、提供程序类型、故障转移主机、基准 DN、绑定账户、绑定密码（只写；从不返回）、用户搜索过滤器、分页大小、启用状态。

- 绑定密码在存储前会使用 `Encryption:Key` 进行加密。
- 更改主机、端口或故障转移主机时，以及将连接安全切换为 `None` 时，都需要重新输入密码。
- `GET /api/v1/providers/selectable` 为**匿名访问**（供登录界面选择器使用），仅返回已启用目录的 ID 和名称，并受速率限制（`providers-selectable`，每分钟 30 次）。
- 控制台会将使用 `None` 的目录标记为*未加密*。

详细信息请参阅[目录 → 运行多个目录](directories.md#several-directories)。

## 角色映射与角色权限

`roles.manage` · `/api/v1/role-mappings`、`/api/v1/roles` · 控制台：*角色映射*、*角色与权限*

将目录组（按 DN）全局或按单个目录映射到角色，并配置每个角色允许执行的操作。Admin 角色权限固定不可更改。请参阅[访问控制](access-control.md)。

## 速率限制

`ratelimits.manage` · `/api/v1/rate-limit-settings` · 控制台：*速率限制*

固定窗口速率限制，无需重启即可动态调整（30 秒内生效）：按客户端地址限制，对于登录请求还会按账户限制。

| 策略 | 适用范围 | 默认值 |
| --- | --- | --- |
| `auth-login` | `/api/v1/auth/login`、`/api/v1/auth/register` | 5 次请求 / 60 秒 |
| `providers-selectable` | `/api/v1/providers/selectable` | 30 次请求 / 60 秒 |
| `auth-login-account` | `/api/v1/auth/login`，按登录名与目录组合限制，不区分来源地址 | 5 次**失败**登录 / 900 秒，超过后返回 `429` 及 `Retry-After` 直至窗口结束；成功登录会清除计数 |

每项策略包含 `permitLimit`、`windowSeconds`、`queueLimit`（挂起等待而非直接拒绝的请求数，默认为 0）和 `enabled`。超出限制时返回 `429`、错误信息及 `Retry-After`。

客户端地址取自 TCP 对端地址，或来自 `ReverseProxy` 中所列代理的 `X-Forwarded-For` 值。如果位于未列出的代理之后，所有用户将共享同一个限流桶。

## 审计日志

`audit.read` · `GET /api/v1/audit-events?pageSize=&pageToken=` · 控制台：*审计日志*及概览页

每次登录以及每条会修改目录或应用设置的命令都会写入审计日志，**无论该操作是被允许、被拒绝还是执行失败**。按最新时间倒序排列。

| 字段 | |
| --- | --- |
| `eventType` | 操作类型，例如 `CreateUser`、`UpdateGroup`、`DeleteComputer`、`UpsertRateLimitSettings` |
| `actor` | 操作者：当前登录的账户，或对于排队批量作业而言是将其加入队列的用户。绝不取自请求体。 |
| `objectId`、`objectDn` | 操作目标对象（如已知） |
| `action`、`details` | 操作描述，对于失败操作包含错误类型与错误信息 |
| `success` | 操作是否成功 |
| `timestamp` | UTC 时间 |

批量操作会为整个批次记录一条条目，并为每一行各记录一条条目。审计日志与其他数据保存在同一数据库中，并由同一进程写入；它记录了发生过的操作，但不具备防篡改特性。

## 控制台

位于 `frontend/` 的 React 控制台。开发环境下运行在 <http://localhost:5500>；在容器中由 nginx 在 8080 端口提供服务。

| 页面 | 显示内容 | 所需权限 |
| --- | --- | --- |
| 登录 | 登录名、密码、目录选择器、语言；仅在开发服务器上显示 API 地址输入框 | — |
| 概览 | 统计计数（用户、目录、角色映射、组、组织单位）、最近审计事件；当前角色无权查看的磁贴会给出相应提示 | 任意 |
| 用户 | 搜索、创建、编辑、删除、原始属性；包含生成器的*批量操作*选项卡 | `users.read` 及以上 |
| 组 | 列出、搜索、创建、编辑、成员管理、删除 | `groups.read` |
| 组织单位 | 列出、搜索、创建、重命名/移动、删除 | `orgunits.read` |
| 计算机 | 列出、搜索、预暂存、编辑、启用/禁用、删除 | `computers.read` |
| LDAP 提供程序 | 数据库中配置的目录 | `providers.manage` |
| 角色映射、角色与权限 | 组 → 角色映射；角色 → 权限配置 | `roles.manage` |
| 速率限制 | 两项限流策略 | `ratelimits.manage` |
| 审计日志 | 分页展示审计事件 | `audit.read` |

侧边栏底部提供主题切换（浅色/深色）、语言选择器以及退出登录按钮（该操作仅会清除浏览器中的令牌；令牌本身在过期前仍然有效）。

菜单和按钮按角色隐藏仅出于界面便利。所有权限控制均由 API 强制执行。

## 语言

支持英语（默认）、俄语、哈萨克语、德语、西班牙语、法语、中文、阿拉伯语和希伯来语。阿拉伯语和希伯来语会采用镜像布局。

控制台会将所选语言作为 `Accept-Language` 请求头发送，因此 API 返回的消息（错误提示、参数校验等）也会使用该语言。任何 API 客户端都可以采用同样的方式。

除英语和俄语外，其余语言翻译均为机器翻译质量。添加新语言只需在 `frontend/src/lib/i18n/` 中新增一个词典文件，并在 API 端新增三个 `.resx` 文件；如果缺少任何消息，前后端的构建或测试都会失败。

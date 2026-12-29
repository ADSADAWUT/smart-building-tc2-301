package handlers

import (
"context"
"encoding/json"
"net/http"
"strconv"
"time"

"github.com/gin-gonic/gin"
"github.com/gorilla/websocket"
"github.com/jackc/pgx/v5/pgxpool"

"tc2301-backend/internal/config"
"tc2301-backend/internal/security"
"tc2301-backend/internal/ws"
)

type Handler struct {
Cfg *config.Config
DB  *pgxpool.Pool
Hub *ws.Hub
}

func (h *Handler) audit(c *gin.Context, status int, sourceType, action string, meta map[string]any) {
ip := c.GetHeader("CF-Connecting-IP")
if ip == "" {
ip = c.ClientIP()
}
var actorID, actorRole, clientGroup *string
if v, ok := c.Get("user_id"); ok {
s := v.(string)
actorID = &s
}
if v, ok := c.Get("role"); ok {
s := v.(string)
actorRole = &s
}
if v, ok := c.Get("client_group"); ok {
s := v.(string)
clientGroup = &s
}
delete(meta, "password")
delete(meta, "token")
delete(meta, "api_key")
rawMeta, _ := json.Marshal(meta)

ctx, cancel := context.WithTimeout(context.Background(), 3*time.Second)
defer cancel()
_, _ = h.DB.Exec(ctx, `
INSERT INTO audit_logs
  (actor_id, actor_role, source_type, client_group, action, endpoint, method, status_code, ip_address, user_agent, meta)
VALUES ($1,$2,$3,$4,$5,$6,$7,$8,$9,$10,$11::jsonb)`,
actorID, actorRole, sourceType, clientGroup, action,
c.Request.URL.Path, c.Request.Method, status, ip, c.Request.UserAgent(), string(rawMeta),
)
}

func (h *Handler) Register(c *gin.Context) {
var req struct {
Email    string `json:"email" binding:"required,email"`
Password string `json:"password" binding:"required,min=8"`
Role     string `json:"role"`
}
if err := c.ShouldBindJSON(&req); err != nil {
c.JSON(http.StatusBadRequest, gin.H{"error": "invalid payload"})
return
}
if req.Role != "" && req.Role != "user" {
h.audit(c, http.StatusForbidden, "auth", "register_admin_blocked", map[string]any{"email": req.Email})
c.JSON(http.StatusForbidden, gin.H{"error": "cannot self-register as admin"})
return
}
hash, err := security.HashPassword(req.Password)
if err != nil {
c.JSON(http.StatusInternalServerError, gin.H{"error": "hash failed"})
return
}
var id int64
err = h.DB.QueryRow(c.Request.Context(),
`INSERT INTO users (email, password_hash, role) VALUES (LOWER($1), $2, 'user') RETURNING id`,
req.Email, hash,
).Scan(&id)
if err != nil {
c.JSON(http.StatusConflict, gin.H{"error": "email already exists"})
return
}
h.audit(c, http.StatusCreated, "auth", "register", map[string]any{"email": req.Email, "user_id": id})
c.JSON(http.StatusCreated, gin.H{"id": id, "role": "user"})
}

func (h *Handler) Login(c *gin.Context) {
var req struct {
Email    string `json:"email" binding:"required"`
Password string `json:"password" binding:"required"`
}
if err := c.ShouldBindJSON(&req); err != nil {
c.JSON(http.StatusBadRequest, gin.H{"error": "invalid payload"})
return
}
var id int64
var hash, role, email string
err := h.DB.QueryRow(c.Request.Context(),
`SELECT id, password_hash, role, email FROM users WHERE email = LOWER($1)`, req.Email,
).Scan(&id, &hash, &role, &email)
if err != nil || !security.VerifyPassword(req.Password, hash) {
h.audit(c, http.StatusUnauthorized, "auth", "login_fail", map[string]any{"email": req.Email})
c.JSON(http.StatusUnauthorized, gin.H{"error": "invalid credentials"})
return
}
token, err := security.SignJWT(h.Cfg.JWTSecret, strconv.FormatInt(id, 10), role, email, 8*time.Hour)
if err != nil {
c.JSON(http.StatusInternalServerError, gin.H{"error": "token error"})
return
}
h.audit(c, http.StatusOK, "auth", "login_success", map[string]any{"email": email})
c.JSON(http.StatusOK, gin.H{"token": token, "role": role, "email": email})
}

func (h *Handler) Simulate(c *gin.Context) {
var req struct {
RoomCode      string  `json:"room_code"`
TemperatureC  float64 `json:"temperature_c" binding:"required"`
HumidityPct   float64 `json:"humidity_pct" binding:"required"`
CO2PPM        int     `json:"co2_ppm" binding:"required"`
PeopleCount   int     `json:"people_count"`
}
if err := c.ShouldBindJSON(&req); err != nil {
c.JSON(http.StatusBadRequest, gin.H{"error": "invalid telemetry payload"})
return
}
if req.RoomCode == "" {
req.RoomCode = "TC2-301"
}
_, err := h.DB.Exec(c.Request.Context(), `
INSERT INTO room_telemetry (room_code, temperature_c, humidity_pct, co2_ppm, people_count)
VALUES ($1,$2,$3,$4,$5)`,
req.RoomCode, req.TemperatureC, req.HumidityPct, req.CO2PPM, req.PeopleCount,
)
if err != nil {
c.JSON(http.StatusInternalServerError, gin.H{"error": "db insert failed"})
return
}
alert := req.CO2PPM >= 1000 || req.TemperatureC >= 30.0
event := gin.H{"type": "telemetry", "room_code": req.RoomCode, "data": req, "alert": alert}
h.Hub.Broadcast(event)
h.audit(c, http.StatusOK, "sim", "simulate_telemetry", map[string]any{"room_code": req.RoomCode, "co2_ppm": req.CO2PPM, "alert": alert})
c.JSON(http.StatusOK, gin.H{"ok": true, "alert": alert})
}

func (h *Handler) DeviceControl(c *gin.Context) {
var req struct {
DeviceKey   string   `json:"device_key" binding:"required"`
IsOn        bool     `json:"is_on"`
TargetTempC *float64 `json:"target_temp_c"`
}
if err := c.ShouldBindJSON(&req); err != nil {
c.JSON(http.StatusBadRequest, gin.H{"error": "invalid control payload"})
return
}
actor := c.GetString("email")
if req.DeviceKey == "all" {
_, _ = h.DB.Exec(c.Request.Context(),
`UPDATE device_states SET is_on=$1, updated_by=$2, updated_at=NOW()`, req.IsOn, actor)
} else {
_, _ = h.DB.Exec(c.Request.Context(),
`UPDATE device_states SET is_on=$1, target_temp_c=COALESCE($2, target_temp_c), updated_by=$3, updated_at=NOW()
 WHERE device_key=$4`, req.IsOn, req.TargetTempC, actor, req.DeviceKey)
}
event := gin.H{"type": "device_state", "source": "admin_api", "command": req}
h.Hub.Broadcast(event)
h.audit(c, http.StatusOK, "user_api", "device_control", map[string]any{"device_key": req.DeviceKey, "is_on": req.IsOn})
c.JSON(http.StatusOK, gin.H{"ok": true})
}

func (h *Handler) ExternalSync(sourceAction string) gin.HandlerFunc {
return func(c *gin.Context) {
var payload map[string]any
_ = c.ShouldBindJSON(&payload)
grp := c.GetString("client_group")
h.Hub.Broadcast(gin.H{"type": sourceAction, "group": grp, "payload": payload})
h.audit(c, http.StatusOK, "external_api", sourceAction, map[string]any{"group": grp})
c.JSON(http.StatusOK, gin.H{"ok": true, "group": grp})
}
}

func (h *Handler) AuditLogs(c *gin.Context) {
limit, _ := strconv.Atoi(c.DefaultQuery("limit", "50"))
if limit <= 0 || limit > 200 {
limit = 50
}
rows, err := h.DB.Query(c.Request.Context(), `
SELECT id, created_at, COALESCE(actor_id,''), COALESCE(actor_role,''), source_type,
       COALESCE(client_group,''), action, endpoint, method, status_code, COALESCE(ip_address,'')
FROM audit_logs ORDER BY created_at DESC LIMIT $1`, limit)
if err != nil {
c.JSON(http.StatusInternalServerError, gin.H{"error": "query failed"})
return
}
defer rows.Close()
type Item struct {
ID          int64     `json:"id"`
CreatedAt   time.Time `json:"created_at"`
ActorID     string    `json:"actor_id"`
ActorRole   string    `json:"actor_role"`
SourceType  string    `json:"source_type"`
ClientGroup string    `json:"client_group"`
Action      string    `json:"action"`
Endpoint    string    `json:"endpoint"`
Method      string    `json:"method"`
StatusCode  int       `json:"status_code"`
IPAddress   string    `json:"ip_address"`
}
items := []Item{}
for rows.Next() {
var it Item
if err := rows.Scan(&it.ID, &it.CreatedAt, &it.ActorID, &it.ActorRole, &it.SourceType,
&it.ClientGroup, &it.Action, &it.Endpoint, &it.Method, &it.StatusCode, &it.IPAddress); err == nil {
items = append(items, it)
}
}
c.JSON(http.StatusOK, gin.H{"items": items})
}

func (h *Handler) WSSync(c *gin.Context) {
upgrader := websocket.Upgrader{
CheckOrigin: func(r *http.Request) bool {
if len(h.Cfg.AllowedWSOrigins) == 0 {
return !h.Cfg.SimAuthModeOn
}
return h.Cfg.AllowedWSOrigins[r.Header.Get("Origin")]
},
}
conn, err := upgrader.Upgrade(c.Writer, c.Request, nil)
if err != nil {
return
}
h.Hub.Add(conn)
defer h.Hub.Remove(conn)
for {
if _, _, err := conn.ReadMessage(); err != nil {
break
}
}
}


func (h *Handler) GetSensors(c *gin.Context) {
c.JSON(http.StatusOK, gin.H{"sensors": []any{}})
}

func (h *Handler) Ventilation(c *gin.Context) {
var payload map[string]any
_ = c.ShouldBindJSON(&payload)
h.audit(c, http.StatusOK, "device", "ventilation", payload)
c.JSON(http.StatusOK, gin.H{"ok": true, "ventilation": payload})
}


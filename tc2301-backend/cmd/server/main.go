package main

import (
"context"
"log"
"time"

"github.com/gin-gonic/gin"
"github.com/jackc/pgx/v5/pgxpool"
"github.com/joho/godotenv"

"tc2301-backend/internal/config"
"tc2301-backend/internal/handlers"
"tc2301-backend/internal/security"
"tc2301-backend/internal/ws"
)

func main() {
_ = godotenv.Load()

cfg, err := config.Load()
if err != nil {
log.Fatal(err)
}

pool, err := pgxpool.New(context.Background(), cfg.DatabaseURL)
if err != nil {
log.Fatal(err)
}
defer pool.Close()

h := &handlers.Handler{
Cfg: cfg,
DB:  pool,
Hub: ws.NewHub(),
}

r := gin.New()
r.Use(gin.Recovery(), security.SecurityHeaders())
_ = r.SetTrustedProxies(cfg.TrustedProxies)

loginLimiter := security.NewIPRateLimiter(15*time.Minute, 10)
extLimiter := security.NewIPRateLimiter(time.Minute, 120)

r.POST("/api/auth/register", h.Register)
r.POST("/api/auth/login", loginLimiter.Middleware(), h.Login)

r.POST("/api/simulate", security.RequireJWT(cfg.JWTSecret, cfg.SimAuthModeOn, "user", "admin"), h.Simulate)
r.GET("/api/sensors", security.RequireJWT(cfg.JWTSecret, cfg.SimAuthModeOn, "user", "admin"), h.GetSensors)
r.POST("/api/ventilation", security.RequireJWT(cfg.JWTSecret, cfg.SimAuthModeOn, "admin"), h.Ventilation)
r.POST("/api/device-control", security.RequireJWT(cfg.JWTSecret, cfg.SimAuthModeOn, "admin"), h.DeviceControl)
r.GET("/api/audit-logs", security.RequireJWT(cfg.JWTSecret, cfg.SimAuthModeOn, "admin"), h.AuditLogs)
r.GET("/ws/sync", security.RequireJWT(cfg.JWTSecret, cfg.SimAuthModeOn, "user", "admin"), h.WSSync)

ext := r.Group("/api/external", extLimiter.Middleware(), security.RequireExternalAPIKey(cfg.ExternalAPIKeys, cfg.SimAuthModeOn))
ext.POST("/simulation", h.ExternalSync("external_simulation"))
ext.POST("/device-control", h.ExternalSync("external_device_control"))

log.Printf("Server running on port %s (AuthEnforced=%v)", cfg.Port, cfg.SimAuthModeOn)
log.Fatal(r.Run(":" + cfg.Port))
}



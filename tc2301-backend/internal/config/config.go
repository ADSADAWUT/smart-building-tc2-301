package config

import (
"encoding/json"
"errors"
"os"
"strings"
)

type Config struct {
Port             string
DatabaseURL      string
SimAuthModeOn    bool
JWTSecret        []byte
ExternalAPIKeys  map[string]string
TrustedProxies   []string
AllowedWSOrigins map[string]bool
}

func Load() (*Config, error) {
dbURL := strings.TrimSpace(os.Getenv("DATABASE_URL"))
if dbURL == "" {
return nil, errors.New("DATABASE_URL is required")
}

jwtSecret := os.Getenv("JWT_SECRET")
if len(jwtSecret) < 16 {
return nil, errors.New("JWT_SECRET must be at least 16 characters")
}

mode := strings.ToLower(strings.TrimSpace(os.Getenv("SIM_AUTH_MODE")))
authOn := mode == "" || mode == "on"

extKeys := map[string]string{}
if raw := strings.TrimSpace(os.Getenv("EXTERNAL_API_KEYS")); raw != "" {
if err := json.Unmarshal([]byte(raw), &extKeys); err != nil {
return nil, errors.New("invalid EXTERNAL_API_KEYS JSON")
}
}

proxies := []string{"127.0.0.1"}
if raw := strings.TrimSpace(os.Getenv("TRUSTED_PROXIES")); raw != "" {
proxies = nil
for _, p := range strings.Split(raw, ",") {
if t := strings.TrimSpace(p); t != "" {
proxies = append(proxies, t)
}
}
}

origins := map[string]bool{}
for _, o := range strings.Split(os.Getenv("ALLOWED_WS_ORIGINS"), ",") {
if t := strings.TrimSpace(o); t != "" {
origins[t] = true
}
}

port := strings.TrimSpace(os.Getenv("PORT"))
if port == "" {
port = "8080"
}

return &Config{
Port:             port,
DatabaseURL:      dbURL,
SimAuthModeOn:    authOn,
JWTSecret:        []byte(jwtSecret),
ExternalAPIKeys:  extKeys,
TrustedProxies:   proxies,
AllowedWSOrigins: origins,
}, nil
}

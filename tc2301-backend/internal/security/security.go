package security

import (
"crypto/subtle"
"errors"
"net/http"
"strings"
"sync"
"time"

"github.com/gin-gonic/gin"
"github.com/golang-jwt/jwt/v5"
"golang.org/x/crypto/bcrypt"
)

type Claims struct {
Role  string `json:"role"`
Email string `json:"email"`
jwt.RegisteredClaims
}

func HashPassword(pw string) (string, error) {
b, err := bcrypt.GenerateFromPassword([]byte(pw), 12)
return string(b), err
}

func VerifyPassword(pw, hash string) bool {
return bcrypt.CompareHashAndPassword([]byte(hash), []byte(pw)) == nil
}

func SignJWT(secret []byte, userID, role, email string, ttl time.Duration) (string, error) {
now := time.Now()
claims := Claims{
Role:  role,
Email: email,
RegisteredClaims: jwt.RegisteredClaims{
Subject:   userID,
IssuedAt:  jwt.NewNumericDate(now),
ExpiresAt: jwt.NewNumericDate(now.Add(ttl)),
},
}
return jwt.NewWithClaims(jwt.SigningMethodHS256, claims).SignedString(secret)
}

func ParseJWT(secret []byte, tokenStr string) (*Claims, error) {
claims := &Claims{}
tok, err := jwt.ParseWithClaims(tokenStr, claims, func(t *jwt.Token) (any, error) {
if t.Method != jwt.SigningMethodHS256 {
return nil, errors.New("unexpected signing method")
}
return secret, nil
})
if err != nil || !tok.Valid {
return nil, errors.New("invalid token")
}
return claims, nil
}

func SecurityHeaders() gin.HandlerFunc {
return func(c *gin.Context) {
c.Header("X-Content-Type-Options", "nosniff")
c.Header("X-Frame-Options", "DENY")
c.Header("Referrer-Policy", "no-referrer")
c.Header("Strict-Transport-Security", "max-age=31536000; includeSubDomains")
c.Next()
}
}

func RequireJWT(secret []byte, authEnforced bool, roles ...string) gin.HandlerFunc {
allowed := map[string]bool{}
for _, r := range roles {
allowed[r] = true
}
return func(c *gin.Context) {
if !authEnforced {
c.Set("user_id", "dev-bypass")
c.Set("role", "admin")
c.Set("email", "dev@local")
c.Next()
return
}
auth := c.GetHeader("Authorization")
if !strings.HasPrefix(auth, "Bearer ") {
c.AbortWithStatusJSON(http.StatusUnauthorized, gin.H{"error": "missing bearer token"})
return
}
claims, err := ParseJWT(secret, strings.TrimSpace(strings.TrimPrefix(auth, "Bearer ")))
if err != nil {
c.AbortWithStatusJSON(http.StatusUnauthorized, gin.H{"error": "invalid or expired token"})
return
}
if len(allowed) > 0 && !allowed[claims.Role] {
c.AbortWithStatusJSON(http.StatusForbidden, gin.H{"error": "forbidden"})
return
}
c.Set("user_id", claims.Subject)
c.Set("role", claims.Role)
c.Set("email", claims.Email)
c.Next()
}
}

func RequireExternalAPIKey(keys map[string]string, authEnforced bool) gin.HandlerFunc {
return func(c *gin.Context) {
if !authEnforced {
grp := c.GetHeader("X-Client-Group")
if grp == "" {
grp = "dev-group"
}
c.Set("client_group", grp)
c.Next()
return
}
provided := c.GetHeader("X-API-Key")
if provided == "" {
c.AbortWithStatusJSON(http.StatusUnauthorized, gin.H{"error": "missing X-API-Key"})
return
}
for grp, secret := range keys {
if len(secret) == len(provided) && subtle.ConstantTimeCompare([]byte(secret), []byte(provided)) == 1 {
c.Set("client_group", grp)
c.Next()
return
}
}
c.AbortWithStatusJSON(http.StatusForbidden, gin.H{"error": "invalid X-API-Key"})
}
}

type IPRateLimiter struct {
mu      sync.Mutex
hits    map[string][]time.Time
window  time.Duration
maxHits int
}

func NewIPRateLimiter(window time.Duration, maxHits int) *IPRateLimiter {
return &IPRateLimiter{hits: map[string][]time.Time{}, window: window, maxHits: maxHits}
}

func (rl *IPRateLimiter) Middleware() gin.HandlerFunc {
return func(c *gin.Context) {
ip := c.ClientIP()
now := time.Now()
cutoff := now.Add(-rl.window)

rl.mu.Lock()
kept := rl.hits[ip][:0]
for _, t := range rl.hits[ip] {
if t.After(cutoff) {
kept = append(kept, t)
}
}
if len(kept) >= rl.maxHits {
rl.hits[ip] = kept
rl.mu.Unlock()
c.AbortWithStatusJSON(http.StatusTooManyRequests, gin.H{"error": "rate limit exceeded"})
return
}
rl.hits[ip] = append(kept, now)
rl.mu.Unlock()
c.Next()
}
}

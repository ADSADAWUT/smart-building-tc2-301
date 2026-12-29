package ws

import (
"encoding/json"
"sync"

"github.com/gorilla/websocket"
)

type Hub struct {
mu      sync.RWMutex
clients map[*websocket.Conn]bool
}

func NewHub() *Hub {
return &Hub{clients: map[*websocket.Conn]bool{}}
}

func (h *Hub) Add(c *websocket.Conn) {
h.mu.Lock()
h.clients[c] = true
h.mu.Unlock()
}

func (h *Hub) Remove(c *websocket.Conn) {
h.mu.Lock()
delete(h.clients, c)
h.mu.Unlock()
_ = c.Close()
}

func (h *Hub) Broadcast(event any) {
raw, err := json.Marshal(event)
if err != nil {
return
}
h.mu.RLock()
defer h.mu.RUnlock()
for conn := range h.clients {
_ = conn.WriteMessage(websocket.TextMessage, raw)
}
}

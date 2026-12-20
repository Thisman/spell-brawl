CREATE TABLE link_signals (
  serial INTEGER PRIMARY KEY AUTOINCREMENT,
  code TEXT NOT NULL,
  sender TEXT NOT NULL,
  recipient TEXT NOT NULL,
  nonce TEXT NOT NULL,
  sent REAL NOT NULL,
  payload TEXT NOT NULL,
  UNIQUE(code, sender, nonce),
  FOREIGN KEY(code,sender) REFERENCES seats(code,id) ON DELETE CASCADE,
  FOREIGN KEY(code,recipient) REFERENCES seats(code,id) ON DELETE CASCADE
);

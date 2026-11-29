//! Minimal HTTP/1.1 client for loopback calls to the backend (health check and shutdown).
//! The backend's desktop endpoint is plain HTTP on 127.0.0.1, so a full HTTP stack is unnecessary.

use std::io::{self, Read, Write};
use std::net::{SocketAddr, TcpStream, ToSocketAddrs};
use std::time::Duration;

use tauri::Url;

const TIMEOUT: Duration = Duration::from_secs(3);

pub fn get(base: &Url, path: &str) -> io::Result<u16> {
    send(base, "GET", path, &[])
}

pub fn post(base: &Url, path: &str, headers: &[(&str, &str)]) -> io::Result<u16> {
    send(base, "POST", path, headers)
}

fn send(base: &Url, method: &str, path: &str, headers: &[(&str, &str)]) -> io::Result<u16> {
    let address = socket_address(base)?;
    let mut stream = TcpStream::connect_timeout(&address, TIMEOUT)?;
    stream.set_read_timeout(Some(TIMEOUT))?;
    stream.set_write_timeout(Some(TIMEOUT))?;

    let mut request = format!(
        "{method} {path} HTTP/1.1\r\nHost: {address}\r\nConnection: close\r\nContent-Length: 0\r\n"
    );
    for (name, value) in headers {
        request.push_str(&format!("{name}: {value}\r\n"));
    }
    request.push_str("\r\n");
    stream.write_all(request.as_bytes())?;

    let mut status_line = [0u8; 12];
    stream.read_exact(&mut status_line)?;
    parse_status(&status_line)
}

fn socket_address(base: &Url) -> io::Result<SocketAddr> {
    let host = base
        .host_str()
        .ok_or_else(|| io::Error::new(io::ErrorKind::InvalidInput, "URL sem host"))?;
    let port = base
        .port_or_known_default()
        .ok_or_else(|| io::Error::new(io::ErrorKind::InvalidInput, "URL sem porta"))?;
    (host, port)
        .to_socket_addrs()?
        .next()
        .ok_or_else(|| io::Error::new(io::ErrorKind::NotFound, "endereço não resolvido"))
}

fn parse_status(status_line: &[u8]) -> io::Result<u16> {
    // "HTTP/1.1 200" — the code sits at bytes 9..12.
    std::str::from_utf8(&status_line[9..12])
        .ok()
        .and_then(|code| code.parse().ok())
        .ok_or_else(|| io::Error::new(io::ErrorKind::InvalidData, "resposta HTTP inválida"))
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn parses_status_code() {
        assert_eq!(parse_status(b"HTTP/1.1 204").unwrap(), 204);
        assert!(parse_status(b"garbage-data").is_err());
    }

    #[test]
    fn resolves_loopback_address() {
        let url = Url::parse("http://127.0.0.1:43123/").unwrap();
        assert_eq!(socket_address(&url).unwrap().to_string(), "127.0.0.1:43123");
    }
}

# The same Postgres version as the db service, because pg_dump can't back up a newer server.
FROM postgres:18-alpine
COPY --chmod=755 ppi-backup /usr/local/bin/
# The Postgres image starts a server and stops on SIGINT. This container does neither.
ENTRYPOINT ["ppi-backup"]
CMD ["schedule"]
STOPSIGNAL SIGTERM

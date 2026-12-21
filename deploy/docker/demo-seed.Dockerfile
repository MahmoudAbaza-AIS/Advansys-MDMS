# Optional demo seeding job (profile demo). Runs only when MDMS_SEED_DEMO=true and is refused in Production.
# Uses the Node.js runtime image, which is available without installing packages from the network.
FROM node:22-alpine
COPY deploy/docker/seed-demo.mjs /opt/mdms/seed-demo.mjs
RUN sed -i 's/\r$//' /opt/mdms/seed-demo.mjs
ENV TZ=UTC
USER node
LABEL org.opencontainers.image.title="Advansys MDMS demo seed" \
      org.opencontainers.image.vendor="Advansys"
ENTRYPOINT ["node", "/opt/mdms/seed-demo.mjs"]
